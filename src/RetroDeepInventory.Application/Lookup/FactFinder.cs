using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Lookup;

/// <param name="Pages">Articles possibles, le plus probable en premier.</param>
/// <param name="Page">Article lu, ou <see langword="null"/>.</param>
/// <param name="Sheet">Valeurs trouvées, ou <see langword="null"/> si la personne doit d'abord choisir un article.</param>
public sealed record FactFinding(IReadOnlyList<WebPage> Pages, WebPage? Page, FactSheet? Sheet)
{
    /// <summary>Pages lues ailleurs que dans Wikipédia.</summary>
    public IReadOnlyList<Uri> Sources { get; init; } = [];

    /// <summary>La recherche ailleurs a échoué, et l'IA a répondu sans elle.</summary>
    public LookupProblem? SearchProblem { get; init; }

    public PhotoReading Photo { get; init; }
}

/// <summary>Ce que l'IA a fait de la photo.</summary>
public enum PhotoReading
{
    NotSent,
    Read,

    /// <summary>La photo ne donne aucune valeur.</summary>
    Empty,

    /// <summary>Le modèle ne lit pas les images.</summary>
    Unsupported,

    /// <summary>La photo est illisible, ou le modèle a échoué.</summary>
    Failed,
}

/// <summary>Enchaîne la recherche d'un article et sa lecture, par l'application ou par l'IA.</summary>
public sealed partial class FactFinder(IWebLookup web, IWebSearch search, IAiLookup ai, AppSettings settings)
{
    /// <summary>Plus grand côté de la photo envoyée. Plus grande, elle remplit la mémoire d'un petit modèle.</summary>
    public const int PhotoSide = 1280;

    private const int MaxPages = 4;
    private const int MaxPagesLength = 7500;

    /// <summary>Lit l'article le plus probable. Si aucun titre ne porte le nom cherché, rend seulement les articles possibles.</summary>
    public async Task<FactFinding> FromWebAsync(FactQuery query, CancellationToken cancellationToken = default)
    {
        var pages = await web.SearchAsync(query, cancellationToken);
        return pages is [{ IsLikely: true } page, ..]
            ? new FactFinding(pages, page, await web.ReadAsync(page, query, cancellationToken))
            : new FactFinding(pages, null, null);
    }

    public async Task<FactFinding> FromPageAsync(
        FactQuery query, IReadOnlyList<WebPage> pages, WebPage page, CancellationToken cancellationToken = default) =>
        new(pages, page, await web.ReadAsync(page, query, cancellationToken));

    /// <summary>
    /// Avec un article sous les yeux, l'IA se trompe beaucoup moins. Une machine rare n'en a souvent pas : ses pages
    /// sont alors cherchées ailleurs, si l'utilisateur a donné une clé. Sans Internet, l'IA répond de mémoire.
    /// </summary>
    /// <param name="server">Serveur et modèle choisis.</param>
    /// <param name="query">Objet à décrire.</param>
    /// <param name="preparePhoto">Rend la photo à montrer, réduite et sans ses informations cachées, ou <see langword="null"/> si elle est illisible.</param>
    /// <param name="cancellationToken">Arrête la demande.</param>
    public async Task<FactFinding> FromAiAsync(
        AiServer server, FactQuery query, Func<CancellationToken, Task<byte[]?>>? preparePhoto = null, CancellationToken cancellationToken = default)
    {
        var (reading, seen) = preparePhoto is not null && settings.SendsPhoto
            ? await ReadPhotoAsync(server, query, preparePhoto, cancellationToken)
            : (PhotoReading.NotSent, null);

        // Ce qui est écrit sur la boîte aide l'IA à reconnaître l'objet. Une valeur saisie l'emporte.
        var known = seen is null ? query : query with { Known = seen.Facts.Concat(query.Known).GroupBy(fact => fact.Key).ToDictionary(group => group.Key, group => group.Last().Value) };
        var (page, article) = settings.AllowsInternet ? await FindArticleAsync(query, cancellationToken) : default;
        IReadOnlyList<FoundPage> found = [];
        LookupProblem? problem = null;
        if (article is null && settings.CanSearchWeb)
        {
            var words = WordsFor(query);
            try
            {
                found = [.. (await search.SearchAsync(settings.WebSearchKey!, words, isDeep: false, cancellationToken)).Pages
                    .Where(entry => Names(entry, query.Name) || NearName.IsIn($"{entry.Title}\n{entry.Text}", query.Name)).DistinctBy(entry => entry.Address).Take(MaxPages)];
                article = found.Count == 0 ? null : ChatPrompts.Join(null, found, words, query.Name, MaxPagesLength);
            }
            catch (LookupException exception)
            {
                problem = exception.Problem;
            }
        }

        return new FactFinding(page is null ? [] : [page], page, Merge(await ai.DescribeAsync(server, known, article, cancellationToken), seen, article is not null))
        {
            Sources = [.. found.Select(entry => entry.Address)],
            SearchProblem = problem,
            Photo = reading,
        };
    }

    private async Task<(PhotoReading Reading, FactSheet? Seen)> ReadPhotoAsync(
        AiServer server, FactQuery query, Func<CancellationToken, Task<byte[]?>> prepare, CancellationToken cancellationToken)
    {
        try
        {
            if (await prepare(cancellationToken) is not { } photo)
            {
                return (PhotoReading.Failed, null);
            }

            var seen = await ai.ReadPhotoAsync(server, query, photo, cancellationToken);
            return (seen is null ? PhotoReading.Unsupported : seen.Facts.Count == 0 ? PhotoReading.Empty : PhotoReading.Read, seen);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or AttachmentRejectedException
            or LookupException { Problem: not LookupProblem.Unreachable })
        {
            // Sans la photo, l'IA peut encore répondre avec le texte.
            return (PhotoReading.Failed, null);
        }
    }

    /// <summary>Une boîte porte parfois la date d'une réédition : l'article l'emporte sur la photo, et la photo sur la mémoire de l'IA.</summary>
    private static FactSheet Merge(FactSheet sheet, FactSheet? seen, bool hasArticle)
    {
        if (seen is null || seen.Facts.Count == 0)
        {
            return sheet;
        }

        var kept = seen.Facts.Where(fact => !hasArticle || !sheet.Facts.ContainsKey(fact.Key)).ToDictionary();
        return new FactSheet(sheet.Facts.Where(fact => !kept.ContainsKey(fact.Key)).Concat(kept).OrderBy(fact => fact.Key).ToDictionary())
        {
            IsUncertain = sheet.IsUncertain,
            IsOnlyFromPhoto = sheet.IsUnknown,
            FromPhoto = [.. kept.Keys],
        };
    }

    /// <summary>Seuls le nom et le fabricant partent, avec des mots fixes.</summary>
    private static string WordsFor(FactQuery query) => string.Join(' ', new[]
    {
        query.Name.Contains(query.Manufacturer ?? string.Empty, StringComparison.OrdinalIgnoreCase) ? null : query.Manufacturer,
        query.Name,
        query.Kind switch
        {
            HardwareKind.Machine => "vintage computer specifications release year processor RAM display",
            HardwareKind.Peripheral => "vintage computer peripheral specifications release year connector",
            _ => "vintage software publisher release year genre",
        },
    }.Where(word => !string.IsNullOrWhiteSpace(word)));

    /// <summary>Une page sur un modèle voisin remplirait la fiche avec les valeurs d'un autre : « PB-300 » n'est pas « PB-3000 ».</summary>
    private static bool Names(FoundPage page, string name)
    {
        var parts = NamePart().Matches(name).Select(part => Regex.Escape(part.Value)).ToList();
        return parts.Count > 0 && Regex.IsMatch(
            $"{page.Title}\n{page.Text}",
            $@"(?<![\p{{L}}\p{{N}}]){string.Join(@"[^\p{L}\p{N}]{0,3}", parts)}(?!\p{{N}})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
    }

    [GeneratedRegex(@"\p{L}+|\p{N}+")]
    private static partial Regex NamePart();

    private async Task<(WebPage? Page, string? Text)> FindArticleAsync(FactQuery query, CancellationToken cancellationToken)
    {
        try
        {
            return await web.SearchAsync(query, cancellationToken) is [{ IsLikely: true } page, ..]
                ? (page, await web.ReadTextAsync(page, cancellationToken))
                : default;
        }
        catch (LookupException)
        {
            // Une panne de Wikipédia n'empêche pas l'IA de répondre.
            return default;
        }
    }
}
