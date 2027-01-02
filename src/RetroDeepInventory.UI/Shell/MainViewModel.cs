using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Overview;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Updates;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.About;
using RetroDeepInventory.UI.Chat;
using RetroDeepInventory.UI.Configuration;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Lookup;
using RetroDeepInventory.UI.Overview;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.ReferenceLists;
using RetroDeepInventory.UI.Search;
using RetroDeepInventory.UI.Storage;

namespace RetroDeepInventory.UI.Shell;

public sealed partial class MainViewModel(
    ICollectionManager collection,
    ICollectionWatcher watcher,
    IHardwareService hardware,
    IReferenceListService<Manufacturer> manufacturers,
    IReferenceListService<Family> families,
    IReferenceListService<Category> categories,
    IReferenceListService<PeripheralType> peripheralTypes,
    IReferenceListService<SoftwareType> softwareTypes,
    IReferenceListService<SoftwareGenre> softwareGenres,
    IReferenceListService<Domain.Platform> platforms,
    IReferenceListService<WorkType> workTypes,
    IReferenceListService<SoftwareMedium> softwareMedia,
    IReferenceListService<OperatingSystemName> operatingSystems,
    IReferenceListService<Condition> conditions,
    IReferenceListService<Location> locations,
    IOverviewReader overview,
    ITableExchange tables,
    IPreferences preferences,
    ICollectionExport export,
    ICollectionImport import,
    FactFinder finder,
    PhotoPreparer photos,
    IAiLookup ai,
    IChatService chat,
    INaturalSearch search,
    ISavedQueries savedQueries,
    ModelLibrary library,
    WebSearchKey searchKey,
    AppSettings settings,
    IAuditLog audit,
    IJournalFiles journals,
    IAutomaticBackup backup,
    IWebServer server,
    IAccountService accounts,
    IAccountArchive archive,
    ICertificateManager certificates,
    IReleaseSource releases,
    IPlatformServices platform,
    ILogger<MainViewModel> logger) : ObservableObject, IDisposable
{
    private const int ExchangeTab = 5;
    private const int SettingsTab = 6;
    private const int AboutTab = 7;
    private const int LabelsSection = 1;
    private const int AiSection = 1;
    private const int BackupSection = 4;
    private const int JournalSection = 6;
    private static readonly TimeSpan BackupCheckInterval = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan ChangeCheckInterval = TimeSpan.FromSeconds(2);

    private DispatcherTimer? _backupTimer;
    private DispatcherTimer? _changeTimer;
    private bool _isFollowing;

    [ObservableProperty]
    private bool _isReady;

    [ObservableProperty]
    private string? _startupError;

    [ObservableProperty]
    private int _selectedTab;

    /// <summary>Partie ouverte dans la page Export et import.</summary>
    [ObservableProperty]
    private int _selectedExchange;

    /// <summary>Partie ouverte dans la page Configuration.</summary>
    [ObservableProperty]
    private int _selectedSettings;

    [ObservableProperty]
    private bool _isAskingToClose;

    /// <summary>L'utilisateur accepte de fermer sans enregistrer.</summary>
    public event EventHandler? CloseConfirmed;

    public OverviewViewModel Overview => field ??= new OverviewViewModel(overview, logger) { Open = OpenRecordAsync };

    public HardwarePageViewModel Machines => field ??= CreatePage(HardwareKind.Machine);

    public HardwarePageViewModel Peripherals => field ??= CreatePage(HardwareKind.Peripheral);

    public HardwarePageViewModel Software => field ??= CreatePage(HardwareKind.Software);

    public HardwarePageViewModel Works => field ??= CreatePage(HardwareKind.Work);

    private HardwarePageViewModel CreatePage(HardwareKind kind) => new(
        kind,
        hardware,
        conditions,
        tables,
        preferences,
        photos,
        new FillViewModel(kind, finder, photos, settings, platform, logger) { OpenAiSettings = ShowAiSettings },
        new ChatViewModel(chat, settings, platform, logger) { OpenAiSettings = ShowAiSettings },
        new SmartSearchViewModel(kind, search, settings, logger) { OpenAiSettings = ShowAiSettings },
        savedQueries,
        platform,
        logger)
    {
        CreateLabel = ShowLabelAsync,
    };

    private HardwarePageViewModel[] Pages => [Machines, Peripherals, Software, Works];

    public ReferenceListViewModel Manufacturers { get; } =
        new(manufacturers, Texts.Get("Manufacturers_Title"), Texts.Get("Manufacturers_Hint"), logger);

    public ReferenceListViewModel Families { get; } =
        new(families, Texts.Get("Families_Title"), Texts.Get("Families_Hint"), logger);

    public ReferenceListViewModel Categories { get; } =
        new(categories, Texts.Get("Categories_Title"), Texts.Get("Categories_Hint"), logger);

    public ReferenceListViewModel PeripheralTypes { get; } =
        new(peripheralTypes, Texts.Get("PeripheralTypes_Title"), Texts.Get("PeripheralTypes_Hint"), logger);

    public ReferenceListViewModel SoftwareTypes { get; } =
        new(softwareTypes, Texts.Get("SoftwareTypes_Title"), Texts.Get("SoftwareTypes_Hint"), logger);

    public ReferenceListViewModel SoftwareGenres { get; } =
        new(softwareGenres, Texts.Get("SoftwareGenres_Title"), Texts.Get("SoftwareGenres_Hint"), logger);

    public ReferenceListViewModel Platforms { get; } =
        new(platforms, Texts.Get("Platforms_Title"), Texts.Get("Platforms_Hint"), logger);

    public ReferenceListViewModel WorkTypes { get; } =
        new(workTypes, Texts.Get("WorkTypes_Title"), Texts.Get("WorkTypes_Hint"), logger);

    public ReferenceListViewModel SoftwareMedia { get; } =
        new(softwareMedia, Texts.Get("SoftwareMedia_Title"), Texts.Get("SoftwareMedia_Hint"), logger);

    public ReferenceListViewModel OperatingSystems { get; } =
        new(operatingSystems, Texts.Get("OperatingSystems_Title"), Texts.Get("OperatingSystems_Hint"), logger);

    public ReferenceListViewModel Conditions { get; } =
        new(conditions, Texts.Get("Conditions_Title"), Texts.Get("Conditions_Hint"), logger);

    public ReferenceListViewModel Locations { get; } =
        new(locations, Texts.Get("Locations_Title"), Texts.Get("Locations_Hint"), logger);

    public TablesViewModel Tables => field ??= new TablesViewModel(tables, platform, logger) { Reload = RefreshAllAsync };

    public LabelsViewModel Labels { get; } = new(tables, preferences, settings, audit, platform, logger);

    public ExportViewModel Export { get; } = new(export, platform, logger);

    public ImportViewModel Import => field ??= new ImportViewModel(import, platform, logger)
    {
        HasUnsavedChanges = () => Pages.Any(page => page.HasUnsavedChanges),
        Reload = ReloadAsync,
    };

    public CollectionViewModel Collection => field ??= new CollectionViewModel(collection, platform, logger)
    {
        HasUnsavedChanges = () => Pages.Any(page => page.HasUnsavedChanges),
        Reload = async () =>
        {
            Import.ResetCommand.Execute(null);
            Tables.CancelImportCommand.Execute(null);
            await ReloadAsync();
            Backup.Refresh();
            StartupError = null;
            IsReady = true;
        },
    };

    public SettingsViewModel Settings { get; } = new(settings, ai, library, searchKey, platform, logger);

    public BackupViewModel Backup { get; } = new(settings, backup, collection, platform, logger);

    public ServerViewModel Server { get; } = new(settings, server, accounts, archive, certificates, platform, logger);

    public JournalsViewModel Journals { get; } = new(settings, audit, journals);

    public AboutViewModel About { get; } = new(releases, platform, logger);

    /// <summary>Efface la copie temporaire d'un import vérifié mais pas confirmé.</summary>
    public void Dispose()
    {
        _backupTimer?.Stop();
        _changeTimer?.Stop();
        Import.ResetCommand.Execute(null);
    }

    public async Task InitializeAsync()
    {
        try
        {
            await collection.StartAsync();
            await watcher.HasChangedAsync();
            await RefreshAllAsync();
            IsReady = true;
        }
        catch (CollectionFileException exception)
        {
            LogStartupFailure(logger, exception);
            StartupError = Texts.Format("Storage_Missing", exception.FilePath);
        }
#pragma warning disable CA1031 // L'utilisateur doit voir l'erreur au lieu d'une fermeture soudaine.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogStartupFailure(logger, exception);
            StartupError = Texts.Get("Error_Startup");
        }

        // Les fiches modifiées dans le navigateur apparaissent ici sans changer de page.
        _changeTimer ??= new DispatcherTimer(ChangeCheckInterval, DispatcherPriority.Background, (_, _) => _ = FollowChangesAsync());
        _changeTimer.Start();

        // Au-delà de ce point, l'application s'utilise pendant la sauvegarde.
        if (IsReady)
        {
            await Server.InitializeAsync();
            await Backup.RunIfDueAsync(isStartup: true);
        }

        _backupTimer ??= new DispatcherTimer(BackupCheckInterval, DispatcherPriority.Background, (_, _) =>
        {
            if (IsReady)
            {
                _ = Backup.RunIfDueAsync(isStartup: false);
            }
        });
        _backupTimer.Start();
    }

    /// <returns><see langword="false"/> si une fiche modifiée demande d'abord une réponse.</returns>
    public bool RequestClose()
    {
        IsAskingToClose = Pages.Any(page => page.HasUnsavedChanges);
        return !IsAskingToClose;
    }

    partial void OnSelectedSettingsChanged(int value)
    {
        if (value == JournalSection)
        {
            Journals.Refresh();
        }
    }

    // Une famille créée dans une fiche doit apparaître dans les listes, et inversement.
    partial void OnSelectedTabChanged(int value)
    {
        Settings.Refresh();
        Backup.Refresh();
        OnSelectedSettingsChanged(SelectedSettings);
        _ = Server.RefreshAsync();
        foreach (var page in Pages)
        {
            page.Chat.Refresh();
            page.Fill.RefreshPhotos();
        }

        _ = RefreshAfterTabChangeAsync();
    }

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

    /// <summary>Relit la collection si elle a changé. L'écran ne perd ni sa position ni une saisie en cours.</summary>
    public async Task FollowChangesAsync()
    {
        if (!IsReady || _isFollowing)
        {
            return;
        }

        _isFollowing = true;
        try
        {
            if (await watcher.HasChangedAsync())
            {
                await Overview.RefreshAsync();
                await Labels.RefreshAsync();
                foreach (var page in Pages)
                {
                    await page.FollowAsync();
                }

                await RefreshListsAsync();
            }
        }
#pragma warning disable CA1031 // La page garde ses dernières valeurs si la base ne répond pas.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogRefreshFailure(logger, exception);
        }
        finally
        {
            _isFollowing = false;
        }
    }

    private async Task ReloadAsync()
    {
        await watcher.HasChangedAsync();
        foreach (var page in Pages)
        {
            await page.ResetAsync();
        }

        await RefreshAllAsync();
    }

    private async Task RefreshAllAsync()
    {
        await Overview.RefreshAsync();
        await Labels.RefreshAsync();
        foreach (var page in Pages)
        {
            await page.RefreshAsync();
        }

        await RefreshListsAsync();
    }

    private async Task RefreshListsAsync()
    {
        foreach (var list in new[] { Manufacturers, Families, Categories, PeripheralTypes, SoftwareTypes, SoftwareGenres, Platforms, SoftwareMedia, OperatingSystems, WorkTypes, Conditions, Locations })
        {
            await list.LoadAsync(list.Selected?.Id);
        }
    }

    private async Task OpenRecordAsync(HardwareKind kind, Guid? id)
    {
        // La fiche d'abord : changer de page relit la fiche ouverte.
        var index = Array.FindIndex(Pages, page => page.Kind == kind);
        if (id is { } wanted)
        {
            await Pages[index].ShowAsync(wanted);
        }

        SelectedTab = index + 1;
    }

    private async Task ShowLabelAsync(Guid id)
    {
        await Labels.ChooseAsync(id);
        SelectedExchange = LabelsSection;
        SelectedTab = ExchangeTab;
    }

    [RelayCommand]
    private void ShowAbout() => SelectedTab = AboutTab;

    [RelayCommand]
    private void ShowSettings() => SelectedTab = SettingsTab;

    [RelayCommand]
    private void ShowBackupSettings()
    {
        SelectedSettings = BackupSection;
        SelectedTab = SettingsTab;
    }

    private void ShowAiSettings()
    {
        SelectedSettings = AiSection;
        SelectedTab = SettingsTab;
    }

    [RelayCommand]
    private void ConfirmClose() => CloseConfirmed?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void StayOpen() => IsAskingToClose = false;

    [LoggerMessage(LogLevel.Critical, "Échec de l'ouverture du stockage")]
    private static partial void LogStartupFailure(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec de l'actualisation")]
    private static partial void LogRefreshFailure(ILogger logger, Exception exception);
}
