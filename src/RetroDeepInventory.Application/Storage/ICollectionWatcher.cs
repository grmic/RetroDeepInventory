namespace RetroDeepInventory.Application.Storage;

/// <summary>Remarque les changements de la collection, d'où qu'ils viennent : navigateur, commande ou logiciel.</summary>
public interface ICollectionWatcher
{
    /// <returns><see langword="true"/> si la collection a changé depuis l'appel précédent. Le premier appel sert de repère.</returns>
    Task<bool> HasChangedAsync(CancellationToken cancellationToken = default);
}
