using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.ReferenceLists;

namespace RetroDeepInventory.UI.Shell;

public sealed partial class MainViewModel(
    IStorageInitializer storage,
    IReferenceListService<Family> families,
    IReferenceListService<Category> categories,
    ILogger<MainViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    private bool _isReady;

    [ObservableProperty]
    private string? _startupError;

    public ReferenceListViewModel Families { get; } =
        new(families, Texts.Get("Families_Title"), Texts.Get("Families_Hint"), logger);

    public ReferenceListViewModel Categories { get; } =
        new(categories, Texts.Get("Categories_Title"), Texts.Get("Categories_Hint"), logger);

    public async Task InitializeAsync()
    {
        try
        {
            await storage.InitializeAsync();
            await Families.LoadAsync();
            await Categories.LoadAsync();
            IsReady = true;
        }
#pragma warning disable CA1031 // L'utilisateur doit voir l'erreur au lieu d'une fermeture soudaine.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogStartupFailure(logger, exception);
            StartupError = Texts.Get("Error_Startup");
        }
    }

    [LoggerMessage(LogLevel.Critical, "Échec de l'ouverture du stockage")]
    private static partial void LogStartupFailure(ILogger logger, Exception exception);
}
