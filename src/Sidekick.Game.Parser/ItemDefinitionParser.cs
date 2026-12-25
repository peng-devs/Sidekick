using System.Text.RegularExpressions;
using FuzzySharp;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Initialization;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
namespace Sidekick.Game.Parser;

public class ItemDefinitionParser(
    ICurrentGameLanguage currentGameLanguage,
    ItemClassProvider itemClassProvider,
    BaseItemProvider baseItemProvider,
    ItemDefinitionProvider itemDefinitionProvider,
    GameTextProvider gameTextProvider
) : IInitializableService
{
    private List<Regex> TrimNameRegexes { get; set; } = [];
    private List<Regex> TrimTypeRegexes { get; set; } = [];

    public Task Initialize()
    {
        TrimNameRegexes = [];
        TryAddTrimRegex(TrimNameRegexes, gameTextProvider.Texts.ItemFoulborn);
        TryAddTrimRegex(TrimTypeRegexes, gameTextProvider.Texts.ItemBlighted);
        TryAddTrimRegex(TrimTypeRegexes, gameTextProvider.Texts.ItemBlightRavaged);

        return Task.CompletedTask;

        void TryAddTrimRegex(List<Regex> regexes, string? gameText)
        {
            if (string.IsNullOrEmpty(gameText)) return;

            var replaceRegex = gameText.Replace("#", @"(.*)");
            regexes.Add(new Regex(replaceRegex));
        }
    }

    public void Parse(Item item)
    {
        item.Type = item.Text.Blocks[0].Lines[^1].Text;
        if (item.Properties.Rarity is Rarity.Rare or Rarity.Unique && item.Text.Blocks[0].Lines.Count >= 4)
        {
            item.Name = item.Text.Blocks[0].Lines[^2].Text;
        }

        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        item.Definition = GetDefinition(itemDefinitionProvider.Definitions, item.Properties.Rarity, item.ItemClass?.Id, item.Type, item.Name)!;
        item.Definition ??= GetDefinitionWithoutWordBoundaries(item.ItemClass?.Id, item.Type)!;
        if (item.Definition == null) throw new UnparsableException("The item definition could not be found.");

        // Poe.ninja does not include item class in the text, so we fill it here in case.
        if (item.Definition.BaseItemIds != null && item.ItemClass == null!)
        {
            var baseItem = baseItemProvider.Definitions.FirstOrDefault(x => item.Definition.BaseItemIds.Contains(x.Id));
            item.ItemClass ??= itemClassProvider.Definitions.FirstOrDefault(x => x.Id == baseItem?.ItemClassId)!;
        }

        ParseVaalGem();

        if (currentGameLanguage.IsEnglish()) item.InvariantDefinition = item.Definition;
        else if (item.Definition.UniqueIds != null && item.Definition.UniqueIds.Count != 0) item.InvariantDefinition = itemDefinitionProvider.InvariantDictionary.GetValueOrDefault(item.Definition.UniqueIds.First());
        else if (item.Definition.BaseItemIds != null && item.Definition.BaseItemIds.Count != 0) item.InvariantDefinition = itemDefinitionProvider.InvariantDictionary.GetValueOrDefault(item.Definition.BaseItemIds.First());
        else if (item.Definition.TradeStaticId != null) item.InvariantDefinition = itemDefinitionProvider.InvariantDictionary.GetValueOrDefault(item.Definition.TradeStaticId);

        item.TradeItem = GetTradeItem(item.Definition.TradeItems, item.Type);
        item.InvariantDefinition ??= GetInvariantFromChineseNames();
        if (item.InvariantDefinition != null) item.InvariantTradeItem = GetTradeItem(item.InvariantDefinition.TradeItems, GetInvariantType() ?? item.InvariantDefinition.Name);

        return;

        // Some uniques exist on more than one base type, like the runemastered ones, so the name alone is not enough to pick the right trade item.
        string? GetInvariantType()
        {
            var baseItemId = item.Definition.BaseItems.FirstOrDefault(x => x.Name == item.TradeItem?.Type)?.Id;
            return baseItemId == null ? GetEnglishName(item.TradeItem?.Type) : itemDefinitionProvider.InvariantBaseItemNames.GetValueOrDefault(baseItemId);
        }

        // The game data has no ids for some items, mostly the ones of a new league, so they can only be matched by name.
        ItemDefinition? GetInvariantFromChineseNames()
        {
            // Uniques on more than one base type have a definition for each, so the type in the item text is more precise than the definition that was found.
            var type = GetEnglishName(item.Type) ?? GetEnglishName(item.TradeItem?.Type);
            if (type == null) return null;

            var name = GetEnglishName(item.TradeItem?.Name);
            if (name == null && item.TradeItem?.Name != null) return null;

            return itemDefinitionProvider.InvariantDefinitions.FirstOrDefault(x => x.TradeItems?.Any(tradeItem => tradeItem.Name == name && tradeItem.Type == type) ?? false);
        }

        string? GetEnglishName(string? name) => item.Game == GameType.Poe2 && currentGameLanguage.IsChinese()
            ? ChineseTradeNames.GetEnglishName(name, item.ItemClass?.Type)
            : null;

        void ParseVaalGem()
        {
            if (item.ItemClass == null) return;

            var canBeVaalGem = item.ItemClass.Type == ItemClass.ActiveSkillGem && item.Text.Blocks.Count > 7;
            if (!canBeVaalGem || item.Text.Blocks[5].Lines.Count <= 0) return;

            var vaalGem = GetDefinition(itemDefinitionProvider.Definitions, item.Properties.Rarity, item.ItemClass.Id, item.Text.Blocks[5].Lines[0].Text, item.Name);
            if (vaalGem != null)
            {
                item.Definition = vaalGem;
            }
        }
    }

    public ItemDefinition? GetInvariant(Rarity rarity, string? type, string? name)
    {
        return GetDefinition(itemDefinitionProvider.InvariantDefinitions, rarity, null, type, name);
    }

    public ItemDefinition? GetInvariant(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        text = text switch
        {
            "exalt" => "exalted",
            _ => text,
        };
        return itemDefinitionProvider.InvariantDictionary.GetValueOrDefault(text);
    }

    private ItemDefinition? GetDefinition(List<ItemDefinition> definitions, Rarity rarity, string? itemClassId, string? type, string? name)
    {
        List<ItemDefinition> results = [];

        if (!string.IsNullOrEmpty(name))
        {
            foreach (var trimNameRegex in TrimNameRegexes)
            {
                name = trimNameRegex.Replace(name, "$1");
            }
        }

        if (!string.IsNullOrEmpty(type))
        {
            foreach (var trimTypeRegex in TrimTypeRegexes)
            {
                type = trimTypeRegex.Replace(type, "$1");
            }
        }

        if (rarity == Rarity.Unique && !string.IsNullOrEmpty(name))
        {
            results.AddRange(definitions.Where(definition => definition.NamePattern != null && definition.NamePattern.IsMatch(name)));
            if (!string.IsNullOrEmpty(type))
            {
                results.RemoveAll(definition => definition.TypePattern != null && !definition.TypePattern.IsMatch(type));
            }
        }
        else if (!string.IsNullOrEmpty(type))
        {
            results.AddRange(definitions.Where(definition => !definition.IsUnique && definition.TypePattern != null && definition.TypePattern.IsMatch(type)));
        }

        var orderedResults = results
            .Select(x =>
            {
                var ratio = 0;

                if (!string.IsNullOrEmpty(name))
                {
                    ratio += Fuzz.Ratio(x.Name, name, FuzzySharp.PreProcess.PreprocessMode.None);
                }

                if (!string.IsNullOrEmpty(type))
                {
                    ratio += Fuzz.Ratio(x.Name, type, FuzzySharp.PreProcess.PreprocessMode.None);
                }

                if (x.BaseItems.Any(baseItem => baseItem.ItemClassId == itemClassId))
                {
                    ratio += 10;
                }

                return new
                {
                    Ratio = ratio,
                    Definition = x,
                };
            })
            .OrderByDescending(x => x.Ratio);

        return orderedResults.Select(x => x.Definition).FirstOrDefault();
    }

    /// <summary>
    /// Finds the base type of an item whose affixes are attached to it, as in 鍛煉的暴擊之碎顱細杖 (base type 碎顱細杖).
    /// Chinese and Japanese don't put spaces between words, so the word boundaries of the type patterns reject these names.
    /// This only runs when the patterns find nothing, and only accepts base types that fit the item's class, because a plain
    /// text search can also find a base type inside an affix or inside a longer base type.
    /// </summary>
    private ItemDefinition? GetDefinitionWithoutWordBoundaries(string? itemClassId, string? type)
    {
        if (string.IsNullOrEmpty(type)) return null;
        if (currentGameLanguage.Language.Code is not ("zh" or "ja")) return null;

        var definitions = itemDefinitionProvider.Definitions
            .Where(x => !x.IsUnique && x.TypePattern != null && !string.IsNullOrEmpty(x.Name))
            .ToList();

        // The game data also lacks some item classes (硬幣, the class of 普洛斯彼羅之幣, is one). With nothing to compare,
        // only the longest base type at the end of the name is safe.
        if (string.IsNullOrEmpty(itemClassId))
        {
            return definitions
                .Where(x => type.EndsWith(x.Name, StringComparison.Ordinal))
                .MaxBy(x => x.Name.Length);
        }

        var classDefinitions = definitions
            .Where(x => x.BaseItems.Any(baseItem => baseItem.ItemClassId == itemClassId))
            .ToList();

        // The game data doesn't link every trade type to a base item (午夜短劍 is one), so the class of those is unknown.
        // The trade category is the closest check left, and the name has to be at the end to make up for it.
        var categories = classDefinitions
            .SelectMany(x => x.TradeItems ?? [])
            .Select(x => x.Category)
            .Where(x => x != null)
            .ToHashSet();
        var unlinkedDefinitions = definitions
            .Where(x => x.BaseItems.Count == 0)
            .Where(x => x.TradeItems?.Any(tradeItem => categories.Contains(tradeItem.Category)) ?? false)
            .Where(x => type.EndsWith(x.Name, StringComparison.Ordinal));

        return classDefinitions
            .Where(x => type.Contains(x.Name, StringComparison.Ordinal))
            .Concat(unlinkedDefinitions)
            .OrderByDescending(x => type.EndsWith(x.Name, StringComparison.Ordinal))
            .ThenByDescending(x => x.Name.Length)
            .FirstOrDefault();
    }

    private static TradeItem? GetTradeItem(List<TradeItem>? tradeItems, string? type)
    {
        var byType = tradeItems?.FirstOrDefault(x => x.Type == type);
        if (byType != null) return byType;

        return tradeItems?.FirstOrDefault();
    }
}
