using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Web;

internal sealed class CollectionReader(
    IHardwareStore store, IReferenceListStore<Condition> conditions, IAttachmentStore files, IPhotoResizer resizer) : ICollectionReader, IDisposable
{
    /// <summary>Une liste demande toutes ses photos à la fois. Les préparer ensemble remplirait la mémoire.</summary>
    private const int MaxPhotosAtOnce = 3;

    private readonly SemaphoreSlim _photos = new(MaxPhotosAtOnce);

    public void Dispose() => _photos.Dispose();

    public async Task<IReadOnlyList<HardwareSummary>> FindAsync(
        HardwareKind kind, HardwareFilter filter, bool seesPersonalData, CancellationToken cancellationToken)
    {
        return HardwareService.Select(
            await ReadAsync(kind, seesPersonalData, cancellationToken), filter, await conditions.ListAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, bool seesPersonalData, TableTexts texts, CancellationToken cancellationToken)
    {
        var items = await ReadAsync(kind, seesPersonalData, cancellationToken);
        var known = await conditions.ListAsync(cancellationToken);
        return TableExchange.RowsOf(kind, items, HardwareService.Select(items, filter, known), includesSold, CellContext.Create(texts, known));
    }

    private async Task<IReadOnlyList<HardwareItem>> ReadAsync(HardwareKind kind, bool seesPersonalData, CancellationToken cancellationToken)
    {
        // Effacer avant de chercher : une recherche ne doit pas confirmer le nom d'un vendeur caché.
        var items = await store.ListAsync(kind, cancellationToken);
        return seesPersonalData ? items : [.. PersonalDataEraser.Erase(items)];
    }

    public async Task<RecordView?> OpenAsync(
        Guid id, bool seesPersonalData, Func<HardwareKind, RecordTexts> texts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (await FindAsync(id, seesPersonalData, cancellationToken) is not { } item)
        {
            return null;
        }

        var kind = item.Model!.Kind;
        var (table, lists) = texts(kind);
        var request = new RecordRequest(id, TableFormat.Html, WithoutPersonalData: false, table, lists);
        var context = CellContext.Create(table, await conditions.ListAsync(cancellationToken));
        return new RecordView(
            kind,
            RecordExport.Describe(HardwareMapper.ToDraft(item) with { Attachments = [] }, request, context, []),
            [.. item.Attachments.Where(file => file.Kind == AttachmentKind.Photo).OrderByDescending(file => file.IsMain).ThenBy(file => file.Order)
                .Select(file => new PhotoLink(file.Id, file.Caption))],
            [.. item.Attachments.Where(file => file.Kind == AttachmentKind.Document).OrderBy(file => file.Order)
                .Select(file => new DocumentLink(file.Id, file.FileName, file.Caption))],
            item.IsPersonal);
    }

    public async Task<HardwareDraft?> ReadDraftAsync(Guid id, bool seesPersonalData, CancellationToken cancellationToken) =>
        await FindAsync(id, seesPersonalData, cancellationToken) is { } item ? HardwareMapper.ToDraft(item) : null;

    private async Task<HardwareItem?> FindAsync(Guid id, bool seesPersonalData, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is not { } item ? null : seesPersonalData ? item : PersonalDataEraser.Erase(item);

    public async Task<DocumentFile?> FindDocumentAsync(Guid itemId, Guid documentId, bool seesPersonalData, CancellationToken cancellationToken)
    {
        // Une facture porte un nom et une adresse.
        var item = seesPersonalData ? await store.FindAsync(itemId, cancellationToken) : null;
        var document = item?.Attachments.Find(file => file.Id == documentId && file.Kind == AttachmentKind.Document);
        return document is not null && files.FindPath(document.StoredName) is { } path ? new DocumentFile(path, document.FileName) : null;
    }

    public async Task<byte[]?> ReadPhotoAsync(Guid itemId, Guid photoId, int maxSide, bool seesPersonalData, CancellationToken cancellationToken)
    {
        // Un document n'est jamais servi par cette voie : une facture peut être une image.
        var item = await FindAsync(itemId, seesPersonalData, cancellationToken);
        var photo = item?.Attachments.Find(file => file.Id == photoId && file.Kind == AttachmentKind.Photo);
        if (photo is null || files.FindPath(photo.StoredName) is not { } path)
        {
            return null;
        }

        await _photos.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() => resizer.ToJpeg(path, maxSide)?.Content, cancellationToken);
        }
        finally
        {
            _photos.Release();
        }
    }
}
