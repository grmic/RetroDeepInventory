using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Application.Lookup;

/// <param name="Pages">Articles possibles, le plus probable en premier.</param>
/// <param name="Page">Article lu, ou <see langword="null"/>.</param>
/// <param name="Sheet">Valeurs trouvées, ou <see langword="null"/> si la personne doit d'abord choisir un article.</param>
public sealed record FactFinding(IReadOnlyList<WebPage> Pages, WebPage? Page, FactSheet? Sheet);

/// <summary>Enchaîne la recherche d'un article et sa lecture, par l'application ou par l'IA.</summary>
public sealed class FactFinder(IWebLookup web, IAiLookup ai, AppSettings settings)
{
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

    /// <summary>Avec un article sous les yeux, l'IA se trompe beaucoup moins. Sans Internet, elle répond de mémoire.</summary>
    public async Task<FactFinding> FromAiAsync(AiServer server, FactQuery query, CancellationToken cancellationToken = default)
    {
        var (page, article) = settings.AllowsInternet ? await FindArticleAsync(query, cancellationToken) : default;
        return new FactFinding(page is null ? [] : [page], page, await ai.DescribeAsync(server, query, article, cancellationToken));
    }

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
