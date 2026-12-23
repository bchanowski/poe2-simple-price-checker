using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PriceChecker;

internal static class ScoutChecks
{
    public static async Task<int> RunAsync()
    {
        using var remote = new ScoutFixture();
        using var http = new HttpClient(remote) { BaseAddress = new Uri("https://example.test/") };
        var client = new ScoutClient(http);
        var leagues = await client.GetLeaguesAsync(default);
        await client.GetLeaguesAsync(default);
        var current = leagues[0];
        var estimate = await client.EstimateAsync(current, new("Headhunter", "Heavy Belt"), default);
        var wrongBase = await client.EstimateAsync(current, new("Headhunter", "Utility Belt"), default);
        var unpriced = await client.EstimateAsync(current, new("Goldrim", "Felt Cap"), default);
        var ambiguous = await client.EstimateAsync(current, new("Example", "Sapphire Ring"), default);
        var standard = await client.EstimateAsync(leagues[1], new("Headhunter", "Heavy Belt"), default);
        var rateLimited = await IsRateLimitedAsync(client, leagues[2]);
        var callCountAtLimit = remote.Requests.Count;
        var cooldown = await IsRateLimitedAsync(client, leagues[2]);

        var cases = new (string Name, bool Passed)[]
        {
            ("Current league first with base-currency pricing", current.Value == "Test League" && estimate == new PriceEstimate(300, "Exalted Orb", 3)),
            ("No estimate for a mismatched base", wrongBase is null),
            ("Zero is an unavailable estimate", unpriced is null),
            ("Ambiguous variant rows have no single estimate", ambiguous is null),
            ("Changing league uses its own prices", standard == new PriceEstimate(10, "Exalted Orb", null)),
            ("Successful responses are cached and league names are escaped", callCountAtLimit == 4 && remote.Requests[1] == "/poe2/Leagues/Test%20League/Items"),
            ("Rate limit prevents immediate repeat requests", rateLimited && cooldown && remote.Requests.Count == callCountAtLimit)
        };

        int failures = 0;
        foreach (var (name, passed) in cases)
        {
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name}");
            if (!passed)
                failures++;
        }

        Console.WriteLine($"{cases.Length - failures}/{cases.Length} pricing checks passed.");
        return failures;
    }

    private static async Task<bool> IsRateLimitedAsync(ScoutClient client, ScoutLeague league)
    {
        try
        {
            await client.EstimateAsync(league, new("Headhunter", "Heavy Belt"), default);
            return false;
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return true;
        }
    }

    private sealed class ScoutFixture : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            if (path == "/poe2/Leagues/Hardcore/Items")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));

            var json = path switch
            {
                "/poe2/Leagues" => """
                    [{"Value":"Standard","IsCurrent":false,"BaseCurrencyText":"Exalted Orb","DivinePrice":100},
                     {"Value":"Test League","IsCurrent":true,"BaseCurrencyText":"Exalted Orb","DivinePrice":100},
                     {"Value":"Hardcore","IsCurrent":false,"BaseCurrencyText":"Exalted Orb","DivinePrice":120}]
                    """,
                "/poe2/Leagues/Test%20League/Items" => """
                    [{"Name":"Headhunter","Type":"Heavy Belt","CurrentPrice":"300"},
                     {"Name":"Goldrim","Type":"Felt Cap","CurrentPrice":0},
                     {"Name":"Example","Type":"Sapphire Ring","CurrentPrice":20},
                     {"Name":"Example","Type":"Sapphire Ring","CurrentPrice":100}]
                    """,
                "/poe2/Leagues/Standard/Items" => """
                    [{"Name":"Headhunter","Type":"Heavy Belt","CurrentPrice":10}]
                    """,
                _ => throw new InvalidOperationException($"Unexpected Scout path {path}.")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
