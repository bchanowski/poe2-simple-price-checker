using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PriceChecker;

internal sealed record ScoutLeague(string Value, bool IsCurrent, string BaseCurrencyText, decimal DivinePrice);

internal sealed record PriceEstimate(decimal Amount, string Currency, decimal? DivineEquivalent);

internal sealed class ScoutClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);
    private readonly Dictionary<string, (DateTimeOffset Expires, ScoutItem[] Items)> catalogs = new(StringComparer.Ordinal);
    private (DateTimeOffset Expires, ScoutLeague[] Leagues) leagueCache;
    private DateTimeOffset retryAfter;

    public async Task<ScoutLeague[]> GetLeaguesAsync(CancellationToken cancellationToken)
    {
        if (leagueCache.Expires > DateTimeOffset.UtcNow)
            return leagueCache.Leagues;

        var leagues = await GetAsync<ScoutLeague[]>("poe2/Leagues", cancellationToken);
        leagues = leagues.Where(league => !string.IsNullOrWhiteSpace(league.Value))
            .DistinctBy(league => league.Value, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(league => league.IsCurrent)
            .ToArray();
        leagueCache = (DateTimeOffset.UtcNow.Add(CacheLifetime), leagues);
        return leagues;
    }

    public async Task<PriceEstimate?> EstimateAsync(ScoutLeague league, UniqueItem item, CancellationToken cancellationToken)
    {
        if (!catalogs.TryGetValue(league.Value, out var catalog) || catalog.Expires <= DateTimeOffset.UtcNow)
        {
            var items = await GetAsync<ScoutItem[]>($"poe2/Leagues/{Uri.EscapeDataString(league.Value)}/Items", cancellationToken);
            catalog = (DateTimeOffset.UtcNow.Add(CacheLifetime), items);
            catalogs[league.Value] = catalog;
        }

        var matches = catalog.Items.Where(entry =>
            string.Equals(item.Name, entry.Name, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(item.BaseType, entry.Type, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (matches.Length != 1 || matches[0].CurrentPrice is not > 0 || string.IsNullOrWhiteSpace(league.BaseCurrencyText))
            return null;

        var amount = matches[0].CurrentPrice.GetValueOrDefault();
        decimal? divineEquivalent = league.DivinePrice > 0 && amount >= league.DivinePrice &&
            !string.Equals(league.BaseCurrencyText, "Divine Orb", StringComparison.OrdinalIgnoreCase)
            ? amount / league.DivinePrice
            : null;
        return new PriceEstimate(amount, league.BaseCurrencyText, divineEquivalent);
    }

    private async Task<T> GetAsync<T>(string relativeUri, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (retryAfter > DateTimeOffset.UtcNow)
            throw new HttpRequestException("POE2 Scout is limiting requests.", null, HttpStatusCode.TooManyRequests);

        using var response = await http.GetAsync(relativeUri, cancellationToken);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var now = DateTimeOffset.UtcNow;
            retryAfter = response.Headers.RetryAfter?.Date ?? now.Add(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
            ?? throw new JsonException("POE2 Scout returned an empty response.");
    }

    private sealed record ScoutItem(string? Name, string? Type, decimal? CurrentPrice);
}
