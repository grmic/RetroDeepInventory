using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web;

/// <summary>Ce que la page Configuration du navigateur peut lire et changer. Elle est réservée à l'administration.</summary>
internal sealed partial class SettingsDesk(
    IAiLookup ai,
    ModelLibrary library,
    WebSearchKey searchKey,
    IAutomaticBackup backup,
    ICollectionManager collection,
    ICertificateManager certificates,
    IReferenceListService<Manufacturer> manufacturers,
    IReferenceListService<Family> families,
    IReferenceListService<Category> categories,
    IReferenceListService<PeripheralType> peripheralTypes,
    IReferenceListService<SoftwareType> softwareTypes,
    IReferenceListService<SoftwareGenre> softwareGenres,
    IReferenceListService<Platform> platforms,
    IReferenceListService<WorkType> workTypes,
    IReferenceListService<SoftwareMedium> softwareMedia,
    IReferenceListService<OperatingSystemName> operatingSystems,
    IReferenceListService<Condition> conditions,
    IReferenceListService<Location> locations,
    ILogger<SettingsDesk> logger)
{
    /// <summary>Carte utilisée par l'IA intégrée au dernier chargement.</summary>
    public ModelPlacement? LastPlacement => library.LastPlacement;

    public CollectionPaths Paths => collection.Paths;

    public CertificateInfo? Certificate => certificates.Find();

    /// <summary>Listes modifiables, désignées par le nom de leur type d'entrée.</summary>
    public IReadOnlyList<(string Key, IReferenceListService Service)> Lists { get; } =
    [
        (nameof(Manufacturer), manufacturers),
        (nameof(Family), families),
        (nameof(Category), categories),
        (nameof(PeripheralType), peripheralTypes),
        (nameof(SoftwareType), softwareTypes),
        (nameof(SoftwareGenre), softwareGenres),
        (nameof(Platform), platforms),
        (nameof(SoftwareMedium), softwareMedia),
        (nameof(OperatingSystemName), operatingSystems),
        (nameof(WorkType), workTypes),
        (nameof(Condition), conditions),
        (nameof(Location), locations),
    ];

    /// <returns>Modèles de ce serveur, ou la raison de l'échec.</returns>
    public async Task<(IReadOnlyList<string> Models, LookupProblem? Problem)> ListModelsAsync(Uri address, CancellationToken cancellationToken)
    {
        try
        {
            return (address == AppSettings.EmbeddedAddress ? library.List() : await ai.ListModelsAsync(address, cancellationToken), null);
        }
        catch (LookupException exception)
        {
            LogAiFailure(logger, exception);
            return ([], exception.Problem);
        }
    }

    /// <returns>Résultat à montrer. Une clé refusée ne remplace pas l'ancienne.</returns>
    public async Task<string> ChangeSearchKeyAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            return LookupLabels.Describe(await searchKey.ChangeAsync(key, cancellationToken));
        }
        catch (LookupException exception)
        {
            LogAiFailure(logger, exception);
            return LookupLabels.DescribeSearch(exception.Problem);
        }
    }

    public void RemoveSearchKey() => searchKey.Remove();

    /// <returns>Date de la dernière sauvegarde, ou <see langword="null"/> si aucune n'est lisible.</returns>
    public DateTime? FindLastBackup()
    {
        try
        {
            return backup.FindLast();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogBackupFailure(logger, exception);
            return null;
        }
    }

    /// <returns>Faux si la sauvegarde a échoué.</returns>
    public async Task<bool> BackUpAsync()
    {
        try
        {
            // Fermer la page ne coupe pas une sauvegarde commencée.
            await backup.RunAsync(CancellationToken.None);
            return true;
        }
#pragma warning disable CA1031 // Un disque plein ou débranché s'explique dans la page.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogBackupFailure(logger, exception);
            return false;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec de la connexion à l'IA")]
    private static partial void LogAiFailure(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec de la sauvegarde")]
    private static partial void LogBackupFailure(ILogger logger, Exception exception);
}
