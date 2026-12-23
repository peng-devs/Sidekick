using System.Text.Json;
using Sidekick.Common.Exceptions;
using Sidekick.Game.ItemDefinitions;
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

        static IEnumerable<string> GetIds(ItemDefinition definition) =>
        [
            .. definition.UniqueIds ?? [],
            .. definition.BaseItemIds ?? [],
            .. definition.TradeStaticId == null ? Array.Empty<string>() : [definition.TradeStaticId],
        ];
    }
}
