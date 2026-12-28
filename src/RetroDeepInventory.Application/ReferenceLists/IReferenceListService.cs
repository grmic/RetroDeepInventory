using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.ReferenceLists;

public sealed record ReferenceItem(Guid Id, string Name);

/// <summary>Cas d'usage d'une liste modifiable, sans dépendre du type d'entrée.</summary>
public interface IReferenceListService
{
    Task<IReadOnlyList<ReferenceItem>> ListAsync(CancellationToken cancellationToken = default);

    Task<ReferenceListOutcome> AddAsync(string name, CancellationToken cancellationToken = default);

    Task<ReferenceListOutcome> RenameAsync(Guid id, string name, CancellationToken cancellationToken = default);

    Task<ReferenceListOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Désigne la liste voulue lors de l'injection de dépendances.</summary>
public interface IReferenceListService<T> : IReferenceListService
    where T : ReferenceEntry;
