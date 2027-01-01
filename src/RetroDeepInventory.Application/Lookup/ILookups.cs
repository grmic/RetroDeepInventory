namespace RetroDeepInventory.Application.Lookup;

/// <param name="Language">Langue de l'article.</param>
/// <param name="Title">Titre de l'article.</param>
/// <param name="Address">Adresse à ouvrir dans un navigateur.</param>
/// <param name="IsLikely">Le titre contient le nom cherché.</param>
public sealed record WebPage(string Language, string Title, Uri Address, bool IsLikely);

/// <summary>Cherche un modèle sur Internet. N'est appelé que si l'utilisateur a autorisé Internet.</summary>
public interface IWebLookup
{
    /// <returns>Pages possibles, la plus probable en premier.</returns>
    Task<IReadOnlyList<WebPage>> SearchAsync(FactQuery query, CancellationToken cancellationToken = default);

    /// <returns>Texte de l'article, raccourci pour qu'une IA locale puisse le lire en entier.</returns>
    Task<string> ReadTextAsync(WebPage page, CancellationToken cancellationToken = default);

    Task<FactSheet> ReadAsync(WebPage page, FactQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Serveur d'IA choisi par l'utilisateur, par exemple LM Studio ou Ollama.</summary>
public sealed record AiServer(Uri Address, string Model);

public interface IAiLookup
{
    Task<IReadOnlyList<string>> ListModelsAsync(Uri address, CancellationToken cancellationToken = default);

    /// <param name="server">Serveur et modèle choisis.</param>
    /// <param name="query">Objet à décrire.</param>
    /// <param name="article">Article à lire. Sans lui, l'IA répond de mémoire et se trompe plus souvent.</param>
    /// <param name="cancellationToken">Arrête la demande.</param>
    Task<FactSheet> DescribeAsync(AiServer server, FactQuery query, string? article, CancellationToken cancellationToken = default);

    /// <summary>Lit les inscriptions visibles sur une photo de l'objet.</summary>
    /// <returns>Valeurs lues, ou <see langword="null"/> si le modèle ne lit pas les images.</returns>
    Task<FactSheet?> ReadPhotoAsync(AiServer server, FactQuery query, ReadOnlyMemory<byte> photo, CancellationToken cancellationToken = default);
}

public enum LookupProblem
{
    Unreachable,
    TooManyRequests,
    UnexpectedAnswer,

    /// <summary>Le fichier du modèle est absent, abîmé ou trop grand pour la mémoire.</summary>
    UnusableModel,

    /// <summary>Le service de recherche refuse la clé.</summary>
    RefusedKey,

    /// <summary>Le compte du service de recherche n'a plus de crédit.</summary>
    NoCredit,

    /// <summary>L'utilisateur n'a pas autorisé Internet.</summary>
    InternetClosed,
}

public sealed class LookupException(LookupProblem problem, Exception? inner = null) : Exception(problem.ToString(), inner)
{
    public LookupProblem Problem => problem;
}
