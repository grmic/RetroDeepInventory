using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Cherche avec Tavily, qui rend le texte des pages. Une recherche simple compte pour un crédit, une recherche poussée pour deux.</summary>
internal sealed class TavilySearch(HttpClient client) : IWebSearch
{
    private const int MaxPages = 8;

    // Sans texte utile : vidéos, images et réseaux sociaux.
    private static readonly string[] Excluded =
        ["youtube.com", "tiktok.com", "facebook.com", "instagram.com", "pinterest.com", "x.com", "twitch.tv", "dailymotion.com"];
    private const int MaxTextLength = 100_000;
    private static readonly Uri Site = new("https://api.tavily.com/");

    public async Task<SearchResult> SearchAsync(string key, string words, bool isDeep, CancellationToken cancellationToken)
    {
        using var content = JsonContent.Create(new
        {
            query = words,
            search_depth = isDeep ? "advanced" : "basic",
            max_results = MaxPages,
            include_raw_content = "text",
            include_answer = "basic",
            exclude_domains = Excluded,
            safe_search = true,
        });
        return Read(await SendAsync(HttpMethod.Post, "search", key, content, cancellationToken), root =>
        {
            var pages = new List<FoundPage>();
            foreach (var result in root.GetProperty("results").EnumerateArray())
            {
                var text = $"{TextOf(result, "content")}\n{TextOf(result, "raw_content")}".Trim();
                if (text.Length > 0
                    && Uri.TryCreate(TextOf(result, "url"), UriKind.Absolute, out var address)
                    && address.Scheme == Uri.UriSchemeHttps
                    && address.UserInfo.Length == 0)
                {
                    pages.Add(new FoundPage(TextOf(result, "title"), address, text[..Math.Min(text.Length, MaxTextLength)]));
                }
            }

            return new SearchResult(TextOf(root, "answer") is { Length: > 0 } answer ? answer : null, pages);
        });
    }

    public async Task<SearchCredits> CheckAsync(string key, CancellationToken cancellationToken) =>
        Read(await SendAsync(HttpMethod.Get, "usage", key, null, cancellationToken), root =>
            Count(root, "key", "usage") is { } used && Count(root, "key", "limit") is { } limit
                ? new SearchCredits(used, limit)
                : new SearchCredits(Count(root, "account", "plan_usage"), Count(root, "account", "plan_limit")));

    private async Task<string> SendAsync(HttpMethod method, string path, string key, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(Site, path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return await client.ReadAsync(request, cancellationToken, status => (int)status switch
        {
            (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden => LookupProblem.RefusedKey,
            432 or 433 => LookupProblem.NoCredit,
            _ => null,
        });
    }

    private static string TextOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : string.Empty;

    private static long? Count(JsonElement root, string part, string name) =>
        root.TryGetProperty(part, out var group) && group.ValueKind == JsonValueKind.Object
        && group.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var count)
            ? count
            : null;

    private static T Read<T>(string text, Func<JsonElement, T> read)
    {
        try
        {
            using var answer = JsonDocument.Parse(text);
            return read(answer.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new LookupException(LookupProblem.UnexpectedAnswer, exception);
        }
    }
}
