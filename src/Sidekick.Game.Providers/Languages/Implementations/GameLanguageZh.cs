
namespace Sidekick.Game.Providers.Languages.Implementations;

public class GameLanguageZh : IGameLanguage
{
    public string Code => "zh";
    public string Label => "Traditional Chinese";

    // The international realm is used instead of pathofexile.tw. It has no Chinese trade site, so queries have to use the invariant (English) item names.
    public string PoeTradeBaseUrl => "https://www.pathofexile.com/trade/";
    public string PoeTradeApiBaseUrl => "https://www.pathofexile.com/api/trade/";
    public string Poe2TradeBaseUrl => "https://www.pathofexile.com/trade2/";
    public string Poe2TradeApiBaseUrl => "https://www.pathofexile.com/api/trade2/";

    public string DescriptionQualityCurrency => "";
    public string DescriptionQualityScarabs => "";
    public string DescriptionQualityCards => "";
    public string DescriptionQualityPackSize => "";
    public string DescriptionQualityRarity => "";
    public string DescriptionHeistLockpicking => "";
    public string DescriptionHeistDemolition => "";
    public string DescriptionHeistAgility => "";
    public string DescriptionHeistCounterThaumaturgy => "";
    public string DescriptionHeistTrap => "";
    public string DescriptionHeistPerception => "";
    public string DescriptionHeistBruteForce => "";
    public string DescriptionHeistDeception => "";
    public string DescriptionHeistEngineering => "";
    public string DescriptionHeistModerateValue => "";
    public string DescriptionHeistHighValue => "";
    public string DescriptionHeistPrecious => "";
    public string DescriptionHeistPriceless => "";
}

