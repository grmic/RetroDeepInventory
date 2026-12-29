using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.ReferenceLists;

internal sealed class ReferenceListService<T>(IReferenceListStore<T> store, Func<string, T> create, IAuditLog audit) : IReferenceListService<T>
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

        return Record(
            AuditAction.EntryAdded, name, await store.TryAddAsync(create(name), cancellationToken) ? ReferenceListOutcome.Success : ReferenceListOutcome.DuplicateName);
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

        var oldName = entry.Name;
        entry.Rename(name);
        return Record(
            AuditAction.EntryRenamed, $"{oldName} → {entry.Name}", await store.TryUpdateAsync(entry, cancellationToken) ? ReferenceListOutcome.Success : ReferenceListOutcome.DuplicateName);
    }

    public async Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var name = (await store.FindAsync(id, cancellationToken))?.Name;
        return Record(AuditAction.EntryDeleted, name, await store.DeleteAsync(id, cancellationToken));
    }

    private ReferenceListOutcome Record(AuditAction action, string? name, ReferenceListOutcome outcome)
    {
        if (outcome == ReferenceListOutcome.Success)
        {
            audit.Write(action, name, typeof(T).Name);
        }

        return outcome;
    }
}
