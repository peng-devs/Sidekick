using Sidekick.Common.Exceptions;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Chinese;

[Collection(Collections.Poe2ChineseFixture)]
public class ChineseParsing(Poe2ChineseFixture fixture)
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
    public void AttachedBaseTypeOfAnotherItemClassIsRejected()
    {
        Assert.Throws<UnparsableException>(() => parser.ParseItem(@"物品種類: 弓
稀有度: 魔法
鍛煉的暴擊之碎顱細杖
--------
物品等級: 80"));
    }
}
