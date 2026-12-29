using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Application.Lookup;

/// <param name="Title">Titre de la page.</param>
/// <param name="Address">Adresse HTTPS à ouvrir dans un navigateur.</param>
/// <param name="Text">Texte de la page, l'extrait lié à la recherche en premier.</param>
public sealed record FoundPage(string Title, Uri Address, string Text);

/// <param name="Summary">Réponse courte proposée par le service, à vérifier dans les pages.</param>
/// <param name="Pages">Pages trouvées, la plus probable en premier.</param>
public sealed record SearchResult(string? Summary, IReadOnlyList<FoundPage> Pages);

/// <param name="Used">Recherches faites ce mois-ci, si le service le dit.</param>
/// <param name="Limit">Recherches permises par mois, si le service le dit.</param>
public sealed record SearchCredits(long? Used, long? Limit);

/// <summary>
/// Service de recherche sur tout Internet. Il lit lui-même les pages : le logiciel ne se connecte jamais aux sites trouvés.
/// N'est appelé que si l'utilisateur a autorisé Internet et donné sa clé.
/// </summary>
public interface IWebSearch
{
    /// <param name="key">Clé du compte.</param>
    /// <param name="words">Question à poser.</param>
    /// <param name="isDeep">Recherche plus poussée, qui coûte deux crédits au lieu d'un.</param>
    /// <param name="cancellationToken">Arrête la demande.</param>
    Task<SearchResult> SearchAsync(string key, string words, bool isDeep, CancellationToken cancellationToken = default);

    /// <summary>Vérifie une clé sans faire de recherche.</summary>
    Task<SearchCredits> CheckAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Garde la clé du service de recherche, une fois acceptée par lui.</summary>
public sealed class WebSearchKey(IWebSearch search, AppSettings settings)
{
    public const int MaxLength = 200;

    /// <exception cref="LookupException">La clé est refusée ou n'a pas pu être vérifiée. L'ancienne clé reste.</exception>
    public async Task<SearchCredits> ChangeAsync(string? key, CancellationToken cancellationToken = default)
    {
        key = key?.Trim() ?? string.Empty;
        if (!settings.AllowsInternet)
        {
            throw new LookupException(LookupProblem.InternetClosed);
        }

        if (key.Length is 0 or > MaxLength || !key.All(IsKeySign))
        {
            throw new LookupException(LookupProblem.RefusedKey);
        }

        var credits = await search.CheckAsync(key, cancellationToken);
        settings.WebSearchKey = key;
        return credits;
    }

    public void Remove() => settings.WebSearchKey = null;

    private static bool IsKeySign(char sign) => char.IsAsciiLetterOrDigit(sign) || sign is '-' or '_' or '.';
}
