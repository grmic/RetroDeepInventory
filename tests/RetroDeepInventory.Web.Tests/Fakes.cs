using System.Runtime.CompilerServices;
using System.Text.Json;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Web.Tests;

internal sealed class FakeAi : IAiEngine
{
    public Dictionary<string, string> Fields { get; } = new() { ["choix"] = "jeu vidéo" };

    public LookupProblem? Problem { get; set; }

    public IReadOnlyList<string> Models { get; set; } = [];

    /// <summary>La réponse s'arrête après son premier morceau, jusqu'à l'arrêt par la personne.</summary>
    public bool IsEndless { get; set; }

    /// <summary>Tout ce que l'IA a reçu.</summary>
    public List<string> Received { get; } = [];

    public bool Runs(Uri address) => true;

    public Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken) => Task.FromResult(Models);

    public bool? Sees { get; set; } = true;

    /// <summary>Photos reçues.</summary>
    public List<byte[]> Photos { get; } = [];

    public Task<bool?> CanSeeAsync(AiServer server, CancellationToken cancellationToken) => Task.FromResult(Sees);

    public Task<string> FillAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, int maxTokens, CancellationToken cancellationToken)
    {
        Received.AddRange(turns.Select(turn => turn.Text));
        Photos.AddRange(turns.Where(turn => turn.Photo is not null).Select(turn => turn.Photo!.Value.ToArray()));
        return Problem is { } problem ? throw new LookupException(problem) : Task.FromResult(JsonSerializer.Serialize(Fields));
    }

    public async IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Received.AddRange(turns.Select(turn => turn.Text));
        yield return "Vérifie les <b>condensateurs</b>";
        if (IsEndless)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        yield return " d'abord.";
    }
}

internal sealed class FakeInternet : IWebLookup
{
    public List<WebPage> Pages { get; } = [];

    public Task<IReadOnlyList<WebPage>> SearchAsync(FactQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WebPage>>([.. Pages]);

    public Task<string> ReadTextAsync(WebPage page, CancellationToken cancellationToken) => Task.FromResult("texte-article");

    public Task<FactSheet> ReadAsync(WebPage page, FactQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new FactSheet(new Dictionary<FactField, string> { [FactField.Year] = "1988", [FactField.Processor] = $"Z80 selon {page.Title}" }));
}

internal sealed class NoModelSource : IModelSource
{
    public Task<Stream> OpenAsync(CatalogModel model, long offset, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class FakeSearch : IWebSearch
{
    public List<FoundPage> Pages { get; } = [];

    public LookupProblem? Problem { get; set; }

    /// <summary>Clé et mots reçus.</summary>
    public List<(string Key, string? Words)> Received { get; } = [];

    public Task<SearchResult> SearchAsync(string key, string words, bool isDeep, CancellationToken cancellationToken)
    {
        Received.Add((key, words));
        return Problem is { } problem ? throw new LookupException(problem) : Task.FromResult(new SearchResult("Résumé du service", [.. Pages]));
    }

    public Task<SearchCredits> CheckAsync(string key, CancellationToken cancellationToken)
    {
        Received.Add((key, null));
        return Problem is { } problem ? throw new LookupException(problem) : Task.FromResult(new SearchCredits(12, 1000));
    }
}
