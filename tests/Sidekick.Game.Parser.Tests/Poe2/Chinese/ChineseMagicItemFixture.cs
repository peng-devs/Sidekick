using Microsoft.Extensions.DependencyInjection;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Providers;
namespace Sidekick.Game.Parser.Tests.Poe2.Chinese;

public class ChineseMagicItemFixture : ParserFixture
{
    protected override GameType GameType => GameType.Poe2;
    protected override string Language => "zh";

    public List<ItemDefinition> ItemDefinitions => TestContext.Services.GetRequiredService<ItemDefinitionProvider>().Definitions;
}
