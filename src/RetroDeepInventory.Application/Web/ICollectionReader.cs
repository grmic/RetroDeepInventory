using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Web;

/// <summary>Textes d'une fiche, dans la langue de la personne qui la lit.</summary>
public sealed record RecordTexts(TableTexts Table, IReadOnlyDictionary<RecordText, string> Lists);

public sealed record PhotoLink(Guid Id, string? Caption);

public sealed record DocumentLink(Guid Id, string FileName, string? Caption);

public sealed record RecordView(
    HardwareKind Kind, RecordDocument Document, IReadOnlyList<PhotoLink> Photos, IReadOnlyList<DocumentLink> Documents, bool IsPersonal);

/// <summary>Document d'une fiche : son chemin sur l'ordinateur du serveur, et le nom choisi par l'utilisateur.</summary>
public sealed record DocumentFile(string Path, string FileName);

/// <summary>Lecture de la collection pour un compte web. Sans accord, les données et les fiches personnelles n'en sortent jamais.</summary>
public interface ICollectionReader
{
    Task<IReadOnlyList<HardwareSummary>> FindAsync(
        HardwareKind kind, HardwareFilter filter, bool seesPersonalData, CancellationToken cancellationToken = default);

    /// <summary>Lignes de la vue Liste, triées par nom.</summary>
    Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, bool seesPersonalData, TableTexts texts, CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> si la fiche n'existe pas.</returns>
    Task<RecordView?> OpenAsync(
        Guid id, bool seesPersonalData, Func<HardwareKind, RecordTexts> texts, CancellationToken cancellationToken = default);

    /// <summary>Contenu d'une fiche, pour en parler avec l'IA.</summary>
    /// <returns><see langword="null"/> si la fiche n'existe pas.</returns>
    Task<HardwareDraft?> ReadDraftAsync(Guid id, bool seesPersonalData, CancellationToken cancellationToken = default);

    /// <returns>Photo réduite en JPEG, sans lieu ni appareil de prise de vue.</returns>
    Task<byte[]?> ReadPhotoAsync(Guid itemId, Guid photoId, int maxSide, bool seesPersonalData, CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> si le document n'existe pas, ou si le compte ne voit pas les données personnelles.</returns>
    Task<DocumentFile?> FindDocumentAsync(Guid itemId, Guid documentId, bool seesPersonalData, CancellationToken cancellationToken = default);
}

/// <summary>Redessine une photo. Les informations cachées dans le fichier d'origine disparaissent.</summary>
public interface IPhotoResizer
{
    /// <returns><see langword="null"/> si la photo est illisible.</returns>
    ResizedPhoto? ToJpeg(string path, int maxSide);

    /// <summary>Redessine une photo qui n'est pas encore dans la collection.</summary>
    /// <returns><see langword="null"/> si la photo est illisible.</returns>
    ResizedPhoto? ToJpeg(Stream content, int maxSide);
}

/// <summary>Photo redessinée en JPEG, avec sa taille en points.</summary>
public sealed record ResizedPhoto(byte[] Content, int Width, int Height);
