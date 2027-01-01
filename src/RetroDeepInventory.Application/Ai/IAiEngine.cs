using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Ai;

/// <summary>Fait tourner un modèle. Le module réseau parle à un serveur, le module de l'IA intégrée lit un fichier.</summary>
public interface IAiEngine
{
    bool Runs(Uri address);

    Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken = default);

    /// <returns>Le modèle lit les images, ou <see langword="null"/> si le serveur ne le dit pas.</returns>
    Task<bool?> CanSeeAsync(AiServer server, CancellationToken cancellationToken = default);

    /// <summary>Oblige le modèle à remplir ces champs, avec leurs seules valeurs permises.</summary>
    /// <returns>Objet JSON, parfois précédé de la réflexion du modèle.</returns>
    Task<string> FillAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, int maxTokens, CancellationToken cancellationToken = default);

    /// <returns>Morceaux de la réponse, dans l'ordre.</returns>
    IAsyncEnumerable<string> AnswerAsync(AiServer server, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken = default);
}

/// <summary>Moteurs disponibles, et lecture de leurs réponses.</summary>
internal static class AiEngines
{
    private const string EndOfThinking = "</think>";

    public static IAiEngine For(this IEnumerable<IAiEngine> engines, Uri address) =>
        engines.FirstOrDefault(engine => engine.Runs(address)) ?? throw new LookupException(LookupProblem.Unreachable);

    /// <returns>Champs remplis, sans les champs vides, ou <see langword="null"/> si la réponse n'est pas un objet JSON.</returns>
    public static async Task<IReadOnlyDictionary<string, string>?> ReadFieldsAsync(
        this IEnumerable<IAiEngine> engines, AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, int maxTokens, CancellationToken cancellationToken)
    {
        var answer = await engines.For(server.Address).FillAsync(server, WithFormat(turns, fields), fields, maxTokens, cancellationToken);

        // Un modèle qui réfléchit écrit parfois du texte, et même des accolades, avant sa réponse.
        var thinking = answer.LastIndexOf(EndOfThinking, StringComparison.Ordinal);
        var start = answer.IndexOf('{', thinking < 0 ? 0 : thinking);
        var end = answer.LastIndexOf('}');
        return start < 0 || end < start
            ? null
            : AiAnswer.Read(answer[start..(end + 1)], root => fields
                .Select(field => (field.Name, Value: root.TryGetProperty(field.Name, out var value) ? value.ToString().Trim() : string.Empty))
                .Where(field => field.Value.Length > 0)
                .ToDictionary(field => field.Name, field => field.Value));
    }

    /// <summary>
    /// Le moteur impose déjà ce format. Un modèle qui ne le connaît pas voudrait écrire autre chose, et remplit mal ses champs.
    /// </summary>
    private static IReadOnlyList<ChatTurn> WithFormat(IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields) =>
    [
        turns[0] with
        {
            Text = $"{turns[0].Text}\nRéponds seulement avec un objet JSON, dans cet ordre : {{{string.Join(", ", fields.Select(field =>
                $"\"{field.Name}\": \"{(field.Choices is null ? "…" : "une valeur de sa liste")}\""))}}}",
        },
        .. turns.Skip(1),
    ];
}
