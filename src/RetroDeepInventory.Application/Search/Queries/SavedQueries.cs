using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Search.Queries;

public enum SavedQueryOutcome
{
    Added,

    /// <summary>Le nom existait déjà : sa requête est remplacée.</summary>
    Replaced,
    InvalidName,
    TooLong,
}

/// <summary>Requêtes gardées par l'utilisateur. Elles sont dans la collection, et servent à toutes ses parties.</summary>
public interface ISavedQueries
{
    /// <returns>Requêtes par ordre alphabétique.</returns>
    Task<IReadOnlyList<SavedQuery>> ListAsync(CancellationToken cancellationToken = default);

    /// <param name="name">Nom choisi.</param>
    /// <param name="filter">Requête déjà lue par <see cref="CollectionQuery.Read"/>, avec ses mots.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<SavedQueryOutcome> SaveAsync(string name, HardwareFilter filter, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

internal sealed class SavedQueries(IReferenceListStore<SavedQuery> store, IAuditLog audit) : ISavedQueries
{
    public async Task<IReadOnlyList<SavedQuery>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync(cancellationToken)).OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)];

    public async Task<SavedQueryOutcome> SaveAsync(string name, HardwareFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (!ReferenceEntry.IsValidName(name))
        {
            return SavedQueryOutcome.InvalidName;
        }

        var query = (filter.Query?.ToNeutral() + (filter.Words is { } words ? $" {CollectionQuery.WordsMark} {words}" : null)).Trim();
        if (!SavedQuery.IsValidQuery(query))
        {
            return SavedQueryOutcome.TooLong;
        }

        var entry = new SavedQuery(name, query);
        if (await store.TryAddAsync(entry, cancellationToken))
        {
            audit.Write(AuditAction.EntryAdded, entry.Name, nameof(SavedQuery));
            return SavedQueryOutcome.Added;
        }

        var known = (await store.ListAsync(cancellationToken)).Single(other => other.NormalizedName == entry.NormalizedName);
        known.Change(query);
        await store.TryUpdateAsync(known, cancellationToken);
        audit.Write(AuditAction.EntryChanged, known.Name, nameof(SavedQuery));
        return SavedQueryOutcome.Replaced;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var name = (await store.FindAsync(id, cancellationToken))?.Name;
        if (await store.DeleteAsync(id, cancellationToken) == ReferenceListOutcome.Success)
        {
            audit.Write(AuditAction.EntryDeleted, name, nameof(SavedQuery));
        }
    }
}
