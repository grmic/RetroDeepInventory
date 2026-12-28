namespace RetroDeepInventory.Application.Storage;

/// <summary>Prépare le stockage au démarrage : création, mise à jour du schéma, listes de départ.</summary>
public interface IStorageInitializer
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
