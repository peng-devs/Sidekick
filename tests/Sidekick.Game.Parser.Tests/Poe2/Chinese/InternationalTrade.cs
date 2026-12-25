using System.Text.Json;
using Sidekick.Common.Exceptions;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Providers.Languages;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Chinese;

[Collection(Collections.Poe2ChineseFixture)]
public class InternationalTrade(Poe2ChineseFixture fixture)
{
    [Theory]
    [InlineData("胸甲", "傳奇", "刺棘寶甲\n生鏽胸甲", "Bramblejack", "Rusted Cuirass")]
    [InlineData("胸甲", "傳奇", "刺棘寶甲\n符煉生鏽胸甲", "Bramblejack", "Runemastered Rusted Cuirass")]
    [InlineData("胸甲", "稀有", "末日 外殼\n生鏽胸甲", null, "Rusted Cuirass")]
    [InlineData("換界石", "稀有", "末日 外殼\n換界石（階級 15）", null, "Waystone (Tier 15)")]
    [InlineData("可堆疊通貨", "通貨", "崇高石", null, "Exalted Orb")]
    [InlineData("可堆疊通貨", "通貨", "燦燿金錠", null, "Auric Gold")]
    [InlineData("匕首", "稀有", "迷途 骨雕\n砥鋒匕首", null, "Honed Dagger")]
    [InlineData("匕首", "稀有", "凋落 斬殺\n儀式匕首", null, "Ritual Dagger")]
    [InlineData("匕首", "稀有", "凋落 斬殺\n詛咒之刃", null, "Hexed Blade")]
    [InlineData("雙手劍", "稀有", "凋落 斬殺\n詛咒之刃", null, "Cursed Blade")]
    [InlineData("細杖", "魔法", "鍛煉的暴擊之碎顱細杖", null, "Skullcrusher Quarterstaff")]
    [InlineData("匕首", "魔法", "帝王的日蝕之午夜短劍", null, "Midnight Dirk")]
    [InlineData("硬幣", "魔法", "- 風暴雕塑者普洛斯彼羅之幣", null, "Prospero's Coin")]
    [InlineData("匕首", "傳奇", "貝爾蒙德之災\n羽翼匕首", "Belmund's Bane", "Winged Dagger")]
    [InlineData("雙手劍", "傳奇", "長卷\n符鍛弧形彎刀", "Hiltless", "Runeforged Arced Blade")]
    public async Task SearchesInternationalSiteWithEnglishNames(string itemClass, string rarity, string names, string? expectedName, string expectedType)
    {
        var item = fixture.Parser.ParseItem($"物品種類: {itemClass}\n稀有度: {rarity}\n{names}\n--------\n物品等級: 80\n");

        var (uri, body) = await fixture.Search(item);

        Assert.Equal("https://www.pathofexile.com/api/trade2/search/Standard", uri.ToString());
        var query = JsonDocument.Parse(body).RootElement.GetProperty("query");
        Assert.Equal(expectedType, query.GetProperty("type").GetString());
        Assert.Equal(expectedName, query.TryGetProperty("name", out var name) ? name.GetString() : null);
    }

    [Fact]
    public async Task UnknownEnglishNameIsNotSearched()
    {
        var item = fixture.Parser.ParseItem("物品種類: 胸甲\n稀有度: 稀有\n末日 外殼\n生鏽胸甲\n--------\n物品等級: 80\n");
        item.InvariantTradeItem = null;

        await Assert.ThrowsAsync<SidekickException>(() => fixture.Search(item));
    }

    /// <summary>
    /// Items without an id can only be found by name. When this fails after a data update, add the missing names to <see cref="ChineseTradeNames"/>.
    /// </summary>
    [Fact]
    public void ChineseTradeItemsWithoutIdsHaveEnglishNames()
    {
        // Unreleased items, and a gem that could be either Pin or Pinned.
        string[] unknown = ["未完成", "釘身", "Cloak of Darkness"];

        var english = fixture.ItemDefinitionProvider.InvariantDefinitions
            .SelectMany(x => x.TradeItems ?? [])
            .Select(x => (x.Name, x.Type))
            .ToHashSet();

        var missing = fixture.ItemDefinitionProvider.Definitions
            .Where(x => !GetIds(x).Any() && !unknown.Contains(x.Name))
            .SelectMany(x => x.TradeItems ?? [])
            .Where(x => !english.Contains((GetEnglishName(x.Name), GetEnglishName(x.Type))))
            .Select(x => x.Text ?? x.Type)
            .ToList();

        Assert.Empty(missing);

        static string? GetEnglishName(string? name) => ChineseTradeNames.GetEnglishName(name, ItemClass.TwoHandSword);
    }

    /// <summary>
    /// Every English trade item that is linked to a game item has to be reachable from the Chinese data.
    /// </summary>
    [Fact]
    public void ChineseDefinitionsCoverEnglishTradeItems()
    {
        var chinese = fixture.ItemDefinitionProvider.Definitions.SelectMany(GetIds).ToHashSet();

        var missing = fixture.ItemDefinitionProvider.InvariantDefinitions
            .Where(x => x.TradeItems is { Count: > 0 } && GetIds(x).Any() && !GetIds(x).Any(chinese.Contains))
            .Select(x => x.Name)
            .ToList();

        Assert.Empty(missing);
    }

    private static IEnumerable<string> GetIds(ItemDefinition definition) =>
    [
        .. definition.UniqueIds ?? [],
        .. definition.BaseItemIds ?? [],
        .. definition.TradeStaticId == null ? Array.Empty<string>() : [definition.TradeStaticId],
    ];
}
