using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Stockage des machines, des périphériques, des logiciels et des ouvrages. Implémenté par le module de données.</summary>
public interface IHardwareStore
{
    /// <summary>Exemplaires avec leur modèle, leurs états, leur emplacement et leurs pièces jointes.</summary>
    Task<IReadOnlyList<HardwareItem>> ListAsync(HardwareKind kind, CancellationToken cancellationToken);

    /// <summary>Exemplaire avec toutes ses données liées.</summary>
    Task<HardwareItem?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<HardwareModel>> ListModelsAsync(HardwareKind kind, CancellationToken cancellationToken);

    Task<int> CountItemsAsync(Guid modelId, CancellationToken cancellationToken);

    /// <summary>Enregistre le modèle et l'exemplaire ensemble, ou rien.</summary>
    Task SaveAsync(HardwareModel model, HardwareItem item, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<HardwareSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken);
}

/// <summary>Valeurs déjà saisies, pour l'auto-complétion.</summary>
/// <param name="MachineNames">Machines de la collection et modèles déjà saisis dans une compatibilité.</param>
public sealed record HardwareSuggestions(
    IReadOnlyList<string> Manufacturers,
    IReadOnlyList<string> UsedManufacturers,
    IReadOnlyList<string> Families,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> PeripheralTypes,
    IReadOnlyList<string> SoftwareTypes,
    IReadOnlyList<string> SoftwareGenres,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> WorkTypes,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Dimensions,
    IReadOnlyList<string> WorkLanguages,
    IReadOnlyList<string> Media,
    IReadOnlyList<string> MediumFormats,
    IReadOnlyList<string> SoftwareLanguages,
    IReadOnlyList<string> Connectors,
    IReadOnlyList<string> Processors,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Locations,
    IReadOnlyList<string> Owners,
    IReadOnlyList<string> Sellers,
    IReadOnlyList<string> Accessories,
    IReadOnlyList<string> AccessoryFunctions,
    IReadOnlyList<string> KeyboardLayouts,
    IReadOnlyList<string> GraphicsCards,
    IReadOnlyList<string> OperatingSystems,
    IReadOnlyList<string> StorageTypes,
    IReadOnlyList<string> StorageInterfaces,
    IReadOnlyList<string> StorageCapacities,
    IReadOnlyList<string> Batteries,
    IReadOnlyList<string> SupplyVoltages,
    IReadOnlyList<string> SupplyConnectors,
    IReadOnlyList<string> ModelNames,
    IReadOnlyList<string> MachineNames,
    IReadOnlyList<string> Borrowers,
    IReadOnlyList<string> LoanPurposes,
    IReadOnlyList<string> UpkeepTasks,
    IReadOnlyList<string> SpecNames,
    string? LastCountry)
{
    /// <summary>Valeurs permises des champs qui viennent d'une liste de l'utilisateur.</summary>
    public IReadOnlyDictionary<FactField, IReadOnlyList<string>> Choices { get; } = new Dictionary<FactField, IReadOnlyList<string>>
    {
        [FactField.Family] = Families,
        [FactField.Category] = Categories,
        [FactField.PeripheralType] = PeripheralTypes,
        [FactField.SoftwareType] = SoftwareTypes,
        [FactField.SoftwareGenre] = SoftwareGenres,
    };
}
