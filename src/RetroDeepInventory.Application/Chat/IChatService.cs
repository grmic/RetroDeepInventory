using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Chat;

public sealed record ConversationSummary(Guid Id, string Title);

public enum ChatStep
{
    CheckingTopic,
    ReadingArticle,
    CheckingArticle,
    SearchingWeb,
    Answering,
}

/// <param name="Step">Étape en cours.</param>
/// <param name="Text">Début de la réponse, vide avant ses premiers mots.</param>
public sealed record ChatProgress(ChatStep Step, string Text);

/// <param name="Record">Fiche ouverte, avec ses changements pas encore enregistrés.</param>
/// <param name="ConversationId">Conversation à poursuivre, ou <see langword="null"/> pour en commencer une.</param>
/// <param name="Question">Texte de l'utilisateur.</param>
/// <param name="Server">Serveur et modèle choisis.</param>
/// <param name="ReadsWikipedia">L'utilisateur accepte une recherche sur Internet.</param>
/// <param name="Refusal">Réponse à une question sans rapport avec le logiciel ou l'informatique.</param>
/// <param name="SearchesWeb">L'IA peut chercher sur tout Internet si l'article ne suffit pas.</param>
public sealed record ChatRequest(
    HardwareDraft Record, Guid? ConversationId, string Question, AiServer Server, bool ReadsWikipedia, string Refusal, bool SearchesWeb = false)
{
    /// <summary>Une question plus longue ne laisserait pas de place à la réponse.</summary>
    public const int MaxQuestionLength = 3000;
}

/// <param name="ConversationId">Conversation qui garde la réponse.</param>
/// <param name="Message">Réponse enregistrée.</param>
/// <param name="Search">Ce que la recherche sur Internet a donné, ou <see langword="null"/> si elle n'était pas permise.</param>
public sealed record ChatAnswer(Guid ConversationId, ConversationMessage Message, SearchReport? Search = null);

/// <param name="Words">Mots envoyés, ou <see langword="null"/> si l'IA n'a pas eu besoin de chercher.</param>
/// <param name="PageCount">Pages lues.</param>
/// <param name="Problem">La recherche a échoué, et l'IA a répondu sans elle.</param>
public sealed record SearchReport(string? Words, int PageCount, LookupProblem? Problem = null);

/// <summary>Dialogue avec l'IA sur une fiche enregistrée.</summary>
public interface IChatService
{
    /// <returns>Conversations de la fiche, la plus récente en premier.</returns>
    Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken = default);

    Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pose une question, puis enregistre la question et sa réponse ensemble. Une réponse arrêtée en route est
    /// enregistrée telle quelle. Un échec n'enregistre rien.
    /// </summary>
    Task<ChatAnswer> AskAsync(ChatRequest request, Action<ChatProgress> report, CancellationToken cancellationToken = default);
}

/// <summary>Conversations de la base. Implémenté par le module de données.</summary>
public interface IConversationStore
{
    Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken);

    /// <summary>Ajoute des messages à la fin, et crée la conversation si elle n'existe pas encore.</summary>
    Task AppendAsync(Conversation conversation, IReadOnlyList<ConversationMessage> messages, CancellationToken cancellationToken);

    Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken);

    Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken);
}

public enum ChatTurnRole
{
    Instructions,
    User,
    Assistant,
}

public sealed record ChatTurn(ChatTurnRole Role, string Text)
{
    /// <summary>Photo en JPEG à montrer au modèle, ou <see langword="null"/>.</summary>
    public ReadOnlyMemory<byte>? Photo { get; init; }
}

/// <param name="Name">Nom du champ, lu par le modèle.</param>
/// <param name="Choices">Valeurs possibles, ou <see langword="null"/> pour un texte libre.</param>
public sealed record AiField(string Name, IReadOnlyList<string>? Choices = null);

/// <summary>Échange avec un modèle d'IA. Le moteur dépend du choix de l'utilisateur.</summary>
public interface IAiChat
{
    /// <returns>Un des choix, ou <see langword="null"/> si la réponse du modèle est inutilisable.</returns>
    Task<string?> ChooseAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<string> choices, CancellationToken cancellationToken = default);

    /// <returns>Champs remplis par le modèle. Les champs vides sont absents.</returns>
    Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, IReadOnlyList<AiField> fields, CancellationToken cancellationToken = default);

    /// <returns>Morceaux de la réponse, dans l'ordre.</returns>
    IAsyncEnumerable<string> AnswerAsync(
        AiServer server, IReadOnlyList<ChatTurn> turns, CancellationToken cancellationToken = default);
}
