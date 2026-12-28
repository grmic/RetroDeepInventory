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

    /// <returns>Fichier à remplir, ou <see langword="null"/> si l'utilisateur renonce.</returns>
    Task<Stream?> CreateFileAsync(string suggestedName);

    Task OpenFileAsync(string path);

    Task OpenPageAsync(Uri address);
}
