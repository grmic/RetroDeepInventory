using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.ReferenceLists;

/// <summary>Stockage d'une liste modifiable. Implémenté par le module de données.</summary>
public interface IReferenceListStore<T>
    where T : ReferenceEntry
{
    Task<IReadOnlyList<T>> ListAsync(CancellationToken cancellationToken);

    Task<T?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <returns><see langword="false"/> si le nom existe déjà.</returns>
    Task<bool> TryAddAsync(T entry, CancellationToken cancellationToken);

    /// <returns><see langword="false"/> si le nom existe déjà.</returns>
    Task<bool> TryUpdateAsync(T entry, CancellationToken cancellationToken);

    /// <returns>Succès, entrée disparue ou entrée encore utilisée.</returns>
    Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
