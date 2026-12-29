namespace RetroDeepInventory.Application.Accounts;

public enum AccountImportProblem
{
    /// <summary>Ce n'est pas un fichier de comptes, ou il est abîmé.</summary>
    Invalid,

    /// <summary>Le fichier est chiffré : mot de passe absent ou faux.</summary>
    WrongPassword,

    /// <summary>Sans compte Administration actif, le serveur ne démarrerait plus.</summary>
    NoAdministrator,
}

/// <summary>Copie des comptes web, dans un fichier séparé de la collection. Il contient les empreintes des mots de passe, jamais les mots de passe.</summary>
public interface IAccountArchive
{
    public const string Extension = ".comptes";

    /// <summary>Contenu d'une sauvegarde locale. Le même état des comptes donne toujours le même contenu.</summary>
    /// <returns><see langword="null"/> s'il n'y a aucun compte.</returns>
    Task<byte[]?> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Écrit les comptes dans un fichier toujours chiffré, puisqu'il peut quitter cet ordinateur.</summary>
    Task ExportAsync(Stream destination, string password, CancellationToken cancellationToken = default);

    /// <summary>Vérifie le fichier entier, puis remplace tous les comptes. Toutes les connexions ouvertes sont fermées.</summary>
    /// <param name="source">Export chiffré, ou sauvegarde automatique.</param>
    /// <param name="password">Mot de passe d'un export chiffré.</param>
    /// <param name="cancellationToken">Annulation.</param>
    /// <returns><see langword="null"/> si les comptes sont remplacés.</returns>
    Task<AccountImportProblem?> ImportAsync(Stream source, string? password, CancellationToken cancellationToken = default);
}
