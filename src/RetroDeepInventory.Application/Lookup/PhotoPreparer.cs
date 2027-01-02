using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Web;

namespace RetroDeepInventory.Application.Lookup;

/// <summary>Prépare une photo de la fiche pour l'IA ou pour l'écran : réduite, dans le bon sens, et sans lieu ni appareil de prise de vue.</summary>
public sealed class PhotoPreparer(IHardwareService hardware, IPhotoResizer resizer)
{
    /// <param name="itemId">Fiche enregistrée, ou <see langword="null"/>.</param>
    /// <param name="photo">Photo de la fiche, même pas encore enregistrée.</param>
    /// <param name="maxSide">Plus grand côté, en points.</param>
    /// <param name="cancellationToken">Arrête la préparation.</param>
    /// <returns><see langword="null"/> si la photo est illisible.</returns>
    public async Task<byte[]?> PrepareAsync(Guid? itemId, AttachmentDraft photo, int maxSide, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photo);
        if (photo.NewFile is { } file)
        {
            await using var content = await hardware.OpenNewFileAsync(file, cancellationToken);
            return await Task.Run(() => resizer.ToJpeg(content, maxSide)?.Content, cancellationToken);
        }

        return itemId is { } id && await hardware.FindAttachmentPathAsync(id, photo.Id, cancellationToken) is { } path
            ? await Task.Run(() => resizer.ToJpeg(path, maxSide)?.Content, cancellationToken)
            : null;
    }
}
