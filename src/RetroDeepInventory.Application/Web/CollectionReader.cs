using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Web;

internal sealed class CollectionReader(
    IHardwareStore store, IReferenceListStore<Condition> conditions, IAttachmentStore files, IPhotoResizer resizer) : ICollectionReader
{
    public async Task<IReadOnlyList<HardwareSummary>> FindAsync(
        HardwareKind kind, HardwareFilter filter, bool seesPersonalData, CancellationToken cancellationToken)
    {
        // Effacer avant de chercher : une recherche ne doit pas confirmer le nom d'un vendeur caché.
        var items = await store.ListAsync(kind, cancellationToken);
        return HardwareService.Select(seesPersonalData ? items : items.Select(PersonalDataEraser.Erase), filter);
    }

    public async Task<RecordView?> OpenAsync(
        Guid id, bool seesPersonalData, Func<HardwareKind, RecordTexts> texts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (await store.FindAsync(id, cancellationToken) is not { } item)
        {
            return null;
        }

        if (!seesPersonalData)
        {
            PersonalDataEraser.Erase(item);
        }

        var kind = item.Model!.Kind;
        var (table, lists) = texts(kind);
        var request = new RecordRequest(id, TableFormat.Html, WithoutPersonalData: false, table, lists);
        var context = CellContext.Create(table, await conditions.ListAsync(cancellationToken));
        return new RecordView(
            kind,
            RecordExport.Describe(HardwareMapper.ToDraft(item), request, context, []),
            [.. item.Attachments.Where(file => file.Kind == AttachmentKind.Photo).OrderByDescending(file => file.IsMain).ThenBy(file => file.Order)
                .Select(file => new PhotoLink(file.Id, file.Caption))]);
    }

    public async Task<byte[]?> ReadPhotoAsync(Guid itemId, Guid photoId, int maxSide, CancellationToken cancellationToken)
    {
        // Un document n'est jamais servi par cette voie : une facture peut être une image.
        var item = await store.FindAsync(itemId, cancellationToken);
        var photo = item?.Attachments.Find(file => file.Id == photoId && file.Kind == AttachmentKind.Photo);
        return photo is not null && files.FindPath(photo.StoredName) is { } path
            ? await Task.Run(() => resizer.ToJpeg(path, maxSide), cancellationToken)
            : null;
    }
}
