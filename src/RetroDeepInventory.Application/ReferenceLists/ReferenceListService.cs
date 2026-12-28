using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.ReferenceLists;

internal sealed class ReferenceListService<T>(IReferenceListStore<T> store, Func<string, T> create) : IReferenceListService<T>
    where T : ReferenceEntry
{
    public async Task<IReadOnlyList<ReferenceItem>> ListAsync(CancellationToken cancellationToken)
    {
        var entries = await store.ListAsync(cancellationToken);
        return [.. entries
            .OrderBy(entry => (entry as Condition)?.Rank ?? 0)
            .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(entry => new ReferenceItem(entry.Id, entry.Name))];
    }

    public async Task<ReferenceListOutcome> AddAsync(string name, CancellationToken cancellationToken)
    {
        if (!ReferenceEntry.IsValidName(name))
        {
            return ReferenceListOutcome.InvalidName;
        }

        return await store.TryAddAsync(create(name), cancellationToken)
            ? ReferenceListOutcome.Success
            : ReferenceListOutcome.DuplicateName;
    }

    public async Task<ReferenceListOutcome> RenameAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        if (!ReferenceEntry.IsValidName(name))
        {
            return ReferenceListOutcome.InvalidName;
        }

        var entry = await store.FindAsync(id, cancellationToken);
        if (entry is null)
        {
            return ReferenceListOutcome.NotFound;
        }

        entry.Rename(name);
        return await store.TryUpdateAsync(entry, cancellationToken)
            ? ReferenceListOutcome.Success
            : ReferenceListOutcome.DuplicateName;
    }

    public Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        store.DeleteAsync(id, cancellationToken);
}
