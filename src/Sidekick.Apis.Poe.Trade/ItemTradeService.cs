using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Apis.Poe.Trade.Clients.Models;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Models;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
namespace Sidekick.Apis.Poe.Trade;

public class ItemTradeService
(
    ILogger<ItemTradeService> logger,
    ICurrentGameLanguage currentGameLanguage,
    IHttpClientFactory httpClientFactory,
    LeagueProvider leagueProvider
) : IItemTradeService
{
    private static JsonSerializerOptions JsonSerializerOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        }
    };

    public async Task<TradeSearchResult> Search(Item item, List<TradeFilter>? filters = null)
    {
        try
        {
            logger.LogInformation("[Trade API] Querying Trade API.");

            // The Chinese game language searches the international trade site, which only knows the English names.
            var tradeItem = currentGameLanguage.IsChinese() ? item.InvariantTradeItem : item.TradeItem;
            var query = GetQueryFromDefinition(tradeItem);

            foreach (var filter in filters ?? [])
            {
                filter.PrepareTradeRequest(query, item);
            }

            // Without a name or a category, the search would return the prices of unrelated items.
            if (tradeItem == null && item.TradeItem != null && query.Filters.TypeFilters?.Filters.Category == null)
            {
                throw new SidekickException("The English name of this item could not be found, so it can't be searched on the international trade site.");
            }

            var uri = new Uri($"{currentGameLanguage.Language.GetTradeApiBaseUrl(item.Game)}search/{GetTradeLeagueSegment()}");

            var request = new QueryRequest()
            {
                Query = query,
            };
            var json = JsonSerializer.Serialize(request, JsonSerializerOptions);

            using var body = new StringContent(json, Encoding.UTF8, "application/json");
            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.PostAsync(uri, body);

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<TradeSearchResult?>(content, JsonSerializerOptions);
            if (result != null) return result;
        }
        catch (SidekickException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Trade API] Exception thrown while querying trade api.");
        }

        throw new ApiErrorException();

        Query GetQueryFromDefinition(TradeItem? tradeItem)
        {
            var query = new Query();

            if (!string.IsNullOrEmpty(tradeItem?.Discriminator))
            {
                query.Type = new TypeDiscriminator()
                {
                    Option = tradeItem.Type,
                    Discriminator = tradeItem.Discriminator,
                };
            }
            else
            {
                query.Type = tradeItem?.Type;
            }

            if (tradeItem?.Category == "monster" && !string.IsNullOrEmpty(tradeItem.Name))
            {
                query.Term = tradeItem.Name;
                query.Type = null;
            }
            else if (!string.IsNullOrEmpty(tradeItem?.Name))
            {
                query.Name = tradeItem.Name;
            }

            return query;
        }
    }

    public async Task<List<TradeResult>> GetResults(GameType game, string queryId, List<string> ids)
    {
        try
        {
            logger.LogInformation($"[Trade API] Fetching Trade API Listings from Query {queryId}.");

            using var httpClient = httpClientFactory.CreateClient(TradeApiHandler.ClientName);
            var response = await httpClient.GetAsync(currentGameLanguage.Language.GetTradeApiBaseUrl(game) + "fetch/" + string.Join(",", ids) + "?query=" + queryId);
            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var content = await response.Content.ReadAsStreamAsync();
            var result = await JsonSerializer.DeserializeAsync<FetchResult<TradeResult?>>(content, JsonSerializerOptions);
            if (result == null)
            {
                return [];
            }

            return result.Result.Where(x => x != null).ToList()!;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, $"[Trade API] Exception thrown when fetching trade API listings from Query {queryId}.");
            throw new SidekickException("Sidekick could not fetch the listings from the trade API.");
        }
    }

    public async Task<Uri> GetTradeUri(GameType game, string queryId)
    {
        var baseUri = new Uri(currentGameLanguage.Language.GetTradeBaseUrl(game) + "search/");
        return new Uri(baseUri, $"{GetTradeLeagueSegment()}/{queryId}");
    }

    // Chinese searches use the international site too, so the Taiwan league ID is never sent.
    private string GetTradeLeagueSegment() => Uri.EscapeDataString(leagueProvider.Current.Id);
}
