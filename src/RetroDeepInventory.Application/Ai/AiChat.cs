using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Ai;

/// <summary>Échanges avec le modèle choisi, sur un serveur ou dans l'application.</summary>
internal sealed class AiChat(IEnumerable<IAiEngine> engines) : IAiChat
{
    private const string SummaryName = "resume";
    private const string ChoiceName = "choix";
    private const int MaxAnswerTokens = 2000;

    public async Task<string?> ChooseAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<string> choices, CancellationToken cancellationToken)
    {
        // Résumer avant de choisir aide beaucoup les petits modèles.
        AiField[] fields = [new(SummaryName), new(ChoiceName, choices)];
        var found = await engines.ReadFieldsAsync(server, turns, fields, MaxAnswerTokens, cancellationToken);
        return found?.GetValueOrDefault(ChoiceName) is { } chosen
            ? choices.FirstOrDefault(choice => string.Equals(choice, chosen, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    public async Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, CancellationToken cancellationToken) =>
        await engines.ReadFieldsAsync(
            server,
            turns,
            [.. fields.Select(field => field with { Choices = field.Choices?.Prepend(string.Empty).Distinct().ToList() })],
            MaxAnswerTokens,
            cancellationToken) ?? new Dictionary<string, string>();

    public IAsyncEnumerable<string> AnswerAsync(AiServer server, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken) =>
        engines.For(server.Address).AnswerAsync(server, turns, cancellationToken);
}
