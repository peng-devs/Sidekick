using Sidekick.Common.Exceptions;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Stats;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Chinese;

[Collection(Collections.Poe2ChineseFixture)]
public class ChineseMagicItemParsing(Poe2ChineseFixture fixture)
{
    private readonly ItemParser parser = fixture.Parser;

    [Fact]
    public void MagicQuarterstaffWithAffixesAttachedToBaseType()
    {
        var actual = parser.ParseItem(@"物品種類: 細杖
稀有度: 魔法
鍛煉的暴擊之碎顱細杖
--------
物理傷害: 92 到 187 (augmented)
暴擊率: 10.00%
每秒攻擊次數: 1.25
--------
需求: 等級 75, 127 敏捷, 50 智慧
--------
插槽: S S");

        Assert.Equal(ItemClass.Warstaff, actual.ItemClass?.Type);
        Assert.Equal(Rarity.Magic, actual.Properties.Rarity);
        Assert.Equal("碎顱細杖", actual.TradeItem?.Type);
        Assert.Equal("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff9Endgame", Assert.Single(actual.Definition.BaseItemIds!));
        Assert.NotNull(actual.InvariantDefinition);
        Assert.Equal(92, actual.Properties.PhysicalDamage?.Min);
        Assert.Equal(187, actual.Properties.PhysicalDamage?.Max);
        Assert.Equal(10, actual.Properties.CriticalHitChance);
        Assert.Equal(1.25, actual.Properties.AttacksPerSecond);
        Assert.Equal(75, actual.Properties.RequiresLevel);
        Assert.Equal(127, actual.Properties.RequiresDexterity);
        Assert.Equal(50, actual.Properties.RequiresIntelligence);
        Assert.Equal(2, actual.Properties.Sockets?.Count);
    }

    [Fact]
    public void MagicDaggerWhoseBaseTypeHasNoBaseItem()
    {
        var actual = parser.ParseItem(@"物品種類: 匕首
稀有度: 魔法
帝王的日蝕之午夜短劍
--------
物理傷害: 27 到 81 (augmented)
暴擊率: 17.00%
每秒攻擊次數: 1.80
--------
需求: 等級 74, 92 敏捷, 72 智慧
--------
物品等級: 80");

        Assert.Equal(ItemClass.Dagger, actual.ItemClass?.Type);
        Assert.Equal("午夜短劍", actual.TradeItem?.Type);
        Assert.Equal(27, actual.Properties.PhysicalDamage?.Min);
        Assert.Equal(81, actual.Properties.PhysicalDamage?.Max);
        Assert.Equal(74, actual.Properties.RequiresLevel);
        Assert.Equal(92, actual.Properties.RequiresDexterity);
        Assert.Equal(72, actual.Properties.RequiresIntelligence);
        Assert.Equal(80, actual.Properties.ItemLevel);
    }

    [Fact]
    public void MagicCoinWhoseItemClassIsNotInTheGameData()
    {
        var actual = parser.ParseItem(@"物品種類: 硬幣
稀有度: 魔法
- 風暴雕塑者普洛斯彼羅之幣
--------
物品等級: 81
--------
{ 前綴 """"(階層：2) }
增加23(15-25)%你的印記技能效果
{ 後綴 ""- 風暴雕塑者""(階層：1) — 元素,閃電,異常狀態 }
擊中的物理傷害也會貢獻至感電機率 — 無法變動的值
--------
已汙染");

        Assert.Null(actual.ItemClass);
        Assert.Equal(Rarity.Magic, actual.Properties.Rarity);
        Assert.Equal("普洛斯彼羅之幣", actual.TradeItem?.Type);
        Assert.Equal(81, actual.Properties.ItemLevel);
        Assert.True(actual.Properties.Corrupted);
        Assert.Equal(2, actual.Stats.Count);

        fixture.AssertHasStat(actual, StatCategory.Explicit, "增加#%你的印記技能效果", 23);
        fixture.AssertHasStat(actual, StatCategory.Explicit, "擊中的物理傷害也會貢獻至感電機率");
    }

    /// <summary>
    /// Base types are added with each data update, so this checks all of them instead of a few known ones.
    /// </summary>
    [Fact]
    public void EveryEquipmentTypeIsFoundBehindAttachedAffixes()
    {
        // The class of a type without a base item is unknown, so any class of its trade category stands in for it.
        var classes = fixture.ItemDefinitionProvider.Definitions
            .Where(x => !x.IsUnique && x.TradeItems is { Count: > 0 })
            .SelectMany(x => x.BaseItems.Select(y => (x.TradeItems![0].Category, y.ItemClass?.Name)))
            .Where(x => x.Category is "weapon" or "armour" or "accessory" or "flask" or "jewel" && !string.IsNullOrEmpty(x.Name))
            .DistinctBy(x => x.Category)
            .ToDictionary(x => x.Category!, x => x.Name!);

        var types = fixture.ItemDefinitionProvider.Definitions
            .Where(x => !x.IsUnique && x.TypePattern != null && x.TradeItems is { Count: > 0 } && classes.ContainsKey(x.TradeItems[0].Category ?? string.Empty))
            .ToList();
        Assert.NotEmpty(types);

        var failures = new List<string>();
        foreach (var definition in types)
        {
            var itemClass = definition.BaseItems.FirstOrDefault()?.ItemClass?.Name ?? classes[definition.TradeItems![0].Category!];
            try
            {
                var actual = parser.ParseItem($"物品種類: {itemClass}\n稀有度: 魔法\n帝王的日蝕之{definition.Name}\n--------\n物品等級: 80");
                if (actual.Definition.Name != definition.Name) failures.Add($"{definition.Name} was read as {actual.Definition.Name}");
            }
            catch (UnparsableException)
            {
                failures.Add($"{definition.Name} ({itemClass}) was not read");
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of {types.Count}:\n" + string.Join("\n", failures.Take(40)));
    }

    [Fact]
    public void AttachedBaseTypeOfAnotherItemClassIsRejected()
    {
        Assert.Throws<UnparsableException>(() => parser.ParseItem(@"物品種類: 弓
稀有度: 魔法
鍛煉的暴擊之碎顱細杖
--------
物品等級: 80"));
    }
}
