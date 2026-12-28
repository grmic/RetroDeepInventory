using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Updates;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.About;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.ReferenceLists;

namespace RetroDeepInventory.UI.Shell;

public sealed partial class MainViewModel(
    IStorageInitializer storage,
    IHardwareService hardware,
    IReferenceListService<Family> families,
    IReferenceListService<Category> categories,
    IReferenceListService<Condition> conditions,
    IReferenceListService<Location> locations,
    ICollectionExport export,
    ICollectionImport import,
    IReleaseSource releases,
    IPlatformServices platform,
    ILogger<MainViewModel> logger) : ObservableObject, IDisposable
{
    private const int AboutTab = 4;

    [ObservableProperty]
    private bool _isReady;

    [ObservableProperty]
    private string? _startupError;

    [ObservableProperty]
    private int _selectedTab;

    [ObservableProperty]
    private bool _isAskingToClose;

    /// <summary>L'utilisateur accepte de fermer sans enregistrer.</summary>
    public event EventHandler? CloseConfirmed;

    public HardwarePageViewModel Machines { get; } =
        new(HardwareKind.Machine, hardware, conditions, platform, logger);

    public HardwarePageViewModel Peripherals { get; } =
        new(HardwareKind.Peripheral, hardware, conditions, platform, logger);

    public ReferenceListViewModel Families { get; } =
        new(families, Texts.Get("Families_Title"), Texts.Get("Families_Hint"), logger);

    public ReferenceListViewModel Categories { get; } =
        new(categories, Texts.Get("Categories_Title"), Texts.Get("Categories_Hint"), logger);

    public ReferenceListViewModel Conditions { get; } =
        new(conditions, Texts.Get("Conditions_Title"), Texts.Get("Conditions_Hint"), logger);

    public ReferenceListViewModel Locations { get; } =
        new(locations, Texts.Get("Locations_Title"), Texts.Get("Locations_Hint"), logger);

    public ExportViewModel Export { get; } = new(export, platform, logger);

    public ImportViewModel Import => field ??= new ImportViewModel(import, platform, logger)
    {
        HasUnsavedChanges = () => Machines.HasUnsavedChanges || Peripherals.HasUnsavedChanges,
        Reload = ReloadAsync,
    };

    public AboutViewModel About { get; } = new(releases, platform, logger);

    /// <summary>Efface la copie temporaire d'un import vérifié mais pas confirmé.</summary>
    public void Dispose() => Import.ResetCommand.Execute(null);

    public async Task InitializeAsync()
    {
        try
        {
            await storage.InitializeAsync();
            await RefreshAllAsync();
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

    /// <returns><see langword="false"/> si une fiche modifiée demande d'abord une réponse.</returns>
    public bool RequestClose()
    {
        IsAskingToClose = Machines.HasUnsavedChanges || Peripherals.HasUnsavedChanges;
        return !IsAskingToClose;
    }

    // Une famille créée dans une fiche doit apparaître dans les listes, et inversement.
    partial void OnSelectedTabChanged(int value) => _ = RefreshAfterTabChangeAsync();

    private async Task RefreshAfterTabChangeAsync()
    {
        try
        {
            await RefreshAllAsync();
        }
#pragma warning disable CA1031 // La page garde ses dernières valeurs si la base ne répond pas.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogRefreshFailure(logger, exception);
        }
    }

    private async Task ReloadAsync()
    {
        await Machines.ResetAsync();
        await Peripherals.ResetAsync();
        await RefreshAllAsync();
    }

    private async Task RefreshAllAsync()
    {
        await Machines.RefreshAsync();
        await Peripherals.RefreshAsync();
        foreach (var list in new[] { Families, Categories, Conditions, Locations })
        {
            await list.LoadAsync(list.Selected?.Id);
        }
    }

    [RelayCommand]
    private void ShowAbout() => SelectedTab = AboutTab;

    [RelayCommand]
    private void ConfirmClose() => CloseConfirmed?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void StayOpen() => IsAskingToClose = false;

    [LoggerMessage(LogLevel.Critical, "Échec de l'ouverture du stockage")]
    private static partial void LogStartupFailure(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec de l'actualisation")]
    private static partial void LogRefreshFailure(ILogger logger, Exception exception);
}
