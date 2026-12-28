using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.UI.Platform;

/// <summary>Ce que l'écran demande au système : choisir ou ouvrir un fichier, ouvrir une page Web.</summary>
public interface IPlatformServices
{
    Task<IReadOnlyList<AttachmentSource>> PickFilesAsync(AttachmentKind kind);

    Task OpenFileAsync(string path);

    Task OpenPageAsync(Uri address);
}
