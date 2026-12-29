using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.UI.Platform;

/// <summary>Ce que l'écran demande au système : choisir ou ouvrir un fichier, ouvrir une page Web.</summary>
public interface IPlatformServices
{
    Task<IReadOnlyList<AttachmentSource>> PickFilesAsync(AttachmentKind kind);

    /// <returns>Export à importer, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<AttachmentSource?> PickArchiveAsync();

    /// <returns>CSV à importer, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<AttachmentSource?> PickTableAsync();

    /// <returns>Chemin d'une base existante, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<string?> PickDatabaseAsync();

    /// <returns>Chemin d'un certificat avec sa clé, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<string?> PickCertificateAsync();

    /// <returns>Fichier de comptes web, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<AttachmentSource?> PickAccountsAsync();

    /// <returns>Chemin d'une base à créer, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<string?> PickNewDatabaseAsync(string suggestedName);

    /// <returns>Chemin d'un dossier, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<string?> PickFolderAsync();

    /// <returns>Fichier à remplir, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<Stream?> CreateFileAsync(string suggestedName);

    Task OpenFileAsync(string path);

    Task OpenPageAsync(Uri address);
}
