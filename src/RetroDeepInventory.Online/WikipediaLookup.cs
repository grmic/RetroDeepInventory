using System.Globalization;
using System.Text;
using System.Text.Json;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Cherche un modèle dans Wikipédia. Seuls son nom et son fabricant sont envoyés.</summary>
internal sealed class WikipediaLookup(HttpClient client) : IWebLookup
{
    private const int PagesPerLanguage = 4;

    // L'anglais d'abord : ses fiches de machines sont les plus complètes.
    private static readonly string[] Languages = ["en", "fr"];

    public async Task<IReadOnlyList<WebPage>> SearchAsync(FactQuery query, CancellationToken cancellationToken)
    {
        var name = Simplify(query.Name);
        var words = string.IsNullOrWhiteSpace(query.Manufacturer) || name.Contains(Simplify(query.Manufacturer), StringComparison.Ordinal)
            ? query.Name
            : $"{query.Manufacturer} {query.Name}";
        var pages = await SearchAsync(words, title => Simplify(title).Contains(name, StringComparison.Ordinal), cancellationToken);

        // Une seule faute de frappe suffit pour que Wikipédia ne trouve rien.
        if (!pages.Any(page => page.IsLikely) && NearName.ToTolerantSearch(query.Manufacturer, query.Name) is { } tolerant)
        {
            var near = await SearchAsync(tolerant, title => IsNear(title, query), cancellationToken);
            pages = [.. near.Where(page => page.IsLikely), .. pages, .. near.Where(page => !page.IsLikely)];
            return [.. pages.DistinctBy(page => page.Address)];
        }

        return [.. pages.OrderBy(page => Rank(Simplify(WithoutPrecision(page.Title)), name, Simplify(query.Manufacturer)))];
    }

    private async Task<List<WebPage>> SearchAsync(string words, Func<string, bool> isLikely, CancellationToken cancellationToken)
    {
        var pages = new List<WebPage>();

        // Wikipédia demande une requête à la fois.
        foreach (var language in Languages)
        {
            using var answer = await GetAsync(
                language,
                $"action=query&list=search&srsearch={Uri.EscapeDataString(words)}&srlimit={PagesPerLanguage}&srprop=",
                cancellationToken);
            pages.AddRange(Read(answer, root => root.GetProperty("query").GetProperty("search").EnumerateArray()
                .Select(page => page.GetProperty("title").GetString()!)
                .Select(title => new WebPage(
                    language,
                    title,
                    new Uri($"https://{language}.wikipedia.org/wiki/{Uri.EscapeDataString(title.Replace(' ', '_'))}"),
                    isLikely(title)))
                .ToList()));
        }

        return pages;
    }

    public async Task<FactSheet> ReadAsync(WebPage page, FactQuery query, CancellationToken cancellationToken) =>
        InfoboxReader.Read(await GetPageAsync(page, "&section=0", cancellationToken), query);

    public async Task<string> ReadTextAsync(WebPage page, CancellationToken cancellationToken) =>
        InfoboxReader.ReadText(await GetPageAsync(page, string.Empty, cancellationToken));

    private async Task<string> GetPageAsync(WebPage page, string part, CancellationToken cancellationToken)
    {
        var language = Languages.First(known => known == page.Language);
        using var answer = await GetAsync(
            language,
            $"action=parse&page={Uri.EscapeDataString(page.Title)}&prop=text{part}&redirects=1&disableeditsection=1",
            cancellationToken);
        return Read(answer, root => root.GetProperty("parse").GetProperty("text").GetString()!);
    }

    private static bool IsNear(string title, FactQuery query) =>
        NearName.IsSame(WithoutPrecision(title), query.Name)
        || NearName.IsSame(WithoutPrecision(title), $"{query.Manufacturer} {query.Name}");

    /// <summary>« Salamander (video game) » porte exactement le nom « Salamander ».</summary>
    private static string WithoutPrecision(string title) =>
        title.EndsWith(')') && title.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var start ? title[..start] : title;

    /// <summary>Le titre exact, puis un titre qui contient le nom, puis le reste.</summary>
    private static int Rank(string title, string name, string manufacturer) =>
        title == name || title == manufacturer + name ? 0 : title.Contains(name, StringComparison.Ordinal) ? 1 : 2;

    /// <summary>« Canon V-20 » et « canon v20 » deviennent identiques.</summary>
    private static string Simplify(string? text) => string.Concat(
        (text ?? string.Empty).Normalize(NormalizationForm.FormD).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private async Task<JsonDocument> GetAsync(string language, string parameters, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, new Uri($"https://{language}.wikipedia.org/w/api.php?{parameters}&format=json&formatversion=2"));
        var text = await client.ReadAsync(request, cancellationToken);
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException exception)
        {
            throw new LookupException(LookupProblem.UnexpectedAnswer, exception);
        }
    }

    private static T Read<T>(JsonDocument answer, Func<JsonElement, T> read)
    {
        try
        {
            return read(answer.RootElement);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or ArgumentNullException)
        {
            throw new LookupException(LookupProblem.UnexpectedAnswer, exception);
        }
    }
}
