using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Providers;
using Xunit;
namespace Sidekick.Game.Parser.Tests.Poe2.Chinese;

[CollectionDefinition(Collections.Poe2ChineseFixture)]
public class Poe2ChineseCollection : ICollectionFixture<Poe2ChineseFixture> {}

public class Poe2ChineseFixture : ParserFixture
{
    protected override GameType GameType => GameType.Poe2;
    protected override string Language => "zh";

    public ItemDefinitionProvider ItemDefinitionProvider => TestContext.Services.GetRequiredService<ItemDefinitionProvider>();

    /// <summary>
    /// Searches with a fake trade site, and returns the address and the body that would have been sent.
    /// </summary>
    public async Task<(Uri Uri, string Body)> Search(Item item)
    {
        var handler = new CapturingHandler();
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, false));

        var service = new ItemTradeService(NullLogger<ItemTradeService>.Instance,
                                           CurrentGameLanguage,
                                           factory.Object,
                                           TestContext.Services.GetRequiredService<LeagueProvider>());
        await service.Search(item);
        return (handler.Uri!, handler.Body!);
    }

    private class CapturingHandler : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"test","result":[],"total":0}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}
