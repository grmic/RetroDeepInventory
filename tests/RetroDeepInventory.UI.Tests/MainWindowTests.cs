using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.About;
using RetroDeepInventory.UI.ReferenceLists;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI.Tests;

public class MainWindowTests
{
    private readonly FakeList<Family> _families = new([.. StarterLists.Families]);
    private readonly FakeList<Category> _categories = new([.. StarterLists.Categories]);

    private readonly FakeReleases _releases = new();
    private readonly FakePlatform _platform = new();
    private readonly AppSettings _settings = new(new FakePreferences());
    private readonly FakeAudit _audit = new();

    [AvaloniaFact]
    public async Task About_page_checks_for_an_update_only_on_demand()
    {
        var (window, main) = await OpenAsync();
        main.ShowAboutCommand.Execute(null);
        window.UpdateLayout();
        Assert.True(window.GetVisualDescendants().OfType<TabItem>().Single(tab => tab.Name == "AboutTab").IsSelected);
        Assert.Null(main.About.Message);
        Assert.StartsWith("MIT License", AboutViewModel.License, StringComparison.Ordinal);

        await main.About.CheckForUpdateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("About_NoRelease"), main.About.Message);

        _releases.Latest = "0.0.1";
        await main.About.CheckForUpdateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("About_UpToDate"), main.About.Message);
        Assert.False(main.About.HasUpdate);

        _releases.Failure = new HttpRequestException("hors ligne");
        await main.About.CheckForUpdateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("About_CheckFailed"), main.About.Message);

        _releases.Failure = null;
        _releases.Latest = "99.0.0";
        await main.About.CheckForUpdateCommand.ExecuteAsync(null);
        Assert.True(main.About.HasUpdate);
        await main.About.OpenDownloadPageCommand.ExecuteAsync(null);
        Assert.Equal(_releases.DownloadPage, Assert.Single(_platform.OpenedPages));
        window.UpdateLayout();
        Screenshot.Save(window, "a-propos.png");
    }

    [AvaloniaFact]
    public async Task User_adds_a_family_with_the_keyboard()
    {
        var (window, main) = await OpenAsync();
        var box = Find<TextBox>(window, "FamiliesView", "NewNameBox");

        box.Focus();
        window.KeyTextInput("Oric");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        Assert.Contains(main.Families.Items, item => item.Name == "Oric");
        Assert.Equal(Texts.Format("List_Added", "Oric"), Find<TextBlock>(window, "FamiliesView", "MessageText").Text);
        Assert.True(string.IsNullOrEmpty(box.Text));
        Screenshot.Save(window, "listes.png");
    }

    [AvaloniaFact]
    public async Task Deleting_asks_for_confirmation()
    {
        var (_, main) = await OpenAsync();
        var list = main.Families;
        list.Selected = list.Items[0];
        var name = list.Selected.Name;

        list.AskDeleteCommand.Execute(null);
        Assert.Equal(Texts.Format("List_ConfirmDelete", name), list.DeleteQuestion);
        Assert.Contains(list.Items, item => item.Name == name);

        await list.DeleteCommand.ExecuteAsync(null);
        Assert.DoesNotContain(list.Items, item => item.Name == name);
        Assert.Null(list.DeleteQuestion);
    }

    [AvaloniaFact]
    public async Task Renaming_keeps_the_selection()
    {
        var (_, main) = await OpenAsync();
        var list = main.Categories;
        list.Selected = list.Items[0];
        Assert.False(list.RenameCommand.CanExecute(null));

        list.EditedName = "Carte d’extension";
        await list.RenameCommand.ExecuteAsync(null);

        Assert.Equal("Carte d’extension", list.Selected?.Name);
    }

    [AvaloniaFact]
    public async Task A_storage_error_shows_a_message()
    {
        var (_, main) = await OpenAsync();
        _families.Failure = new IOException("disque plein");
        main.Families.NewName = "Oric";

        await main.Families.AddCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Error_Storage"), main.Families.Message);
        Assert.Equal("Oric", main.Families.NewName);
    }

    [AvaloniaFact]
    public async Task A_startup_error_hides_the_lists()
    {
        var (window, main) = await OpenAsync(new FakeStorage(new IOException("illisible")));

        Assert.False(main.IsReady);
        Assert.Equal(Texts.Get("Error_Startup"), window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Name == "StartupErrorText").Text);
    }

    [AvaloniaFact]
    public async Task Settings_changed_in_the_browser_appear_after_a_tab_change()
    {
        var (_, main) = await OpenAsync();
        _settings.LogsAccess = true;
        _settings.BackupCount = 4;
        _settings.AiAddress = AppSettings.OllamaAddress;
        _settings.AiModel = "qwen";
        main.SelectedTab = 0;
        main.SelectedTab = 6;
        main.SelectedSettings = 6;
        Assert.True(main.Journals.LogsAccess);
        Assert.Equal(4, main.Backup.Count);
        Assert.Equal((AppSettings.OllamaAddress, "qwen"), (main.Settings.Server.Value, main.Settings.Model));
        Assert.Equal((AppSettings.OllamaAddress, "qwen"), (_settings.AiAddress, _settings.AiModel));
    }

    [AvaloniaFact]
    public async Task The_audit_journal_is_shown_with_its_settings()
    {
        var (window, main) = await OpenAsync();
        _audit.Write(AuditAction.RecordChanged, "Toshiba HX-10", "Seller,ConditionId");
        _audit.Write(AuditAction.SettingChanged, "sauvegarde.frequence", "Weekly");
        main.SelectedSettings = 6;
        window.UpdateLayout();
        Assert.Equal($"Toshiba HX-10 · {Texts.Get("Hardware_Seller")}, {Texts.Get("Hardware_Condition")}", main.Journals.Rows[1].About);
        Assert.Equal($"{Texts.Get("Backup_Frequency")} · {Texts.Get("Backup_Weekly")}", main.Journals.Rows[0].About);
        Assert.All(Enum.GetValues<AuditAction>(), action => Assert.NotEmpty(JournalLabels.ActionLabel(action)));
        Screenshot.Save(window, "journaux.png");
    }

    private async Task<(MainWindow Window, MainViewModel Main)> OpenAsync(FakeStorage? storage = null)
    {
        var accounts = FakeAccounts.CreateService();
        var main = new MainViewModel(
            storage ?? new FakeStorage(),
            new NoWatcher(),
            new EmptyHardware(),
            new FakeList<Manufacturer>([.. StarterLists.Manufacturers]),
            _families,
            _categories,
            new FakeList<PeripheralType>([.. StarterLists.PeripheralTypes]),
            new FakeList<SoftwareType>([.. StarterLists.SoftwareTypes]),
            new FakeList<SoftwareGenre>([.. StarterLists.SoftwareGenres]),
            new FakeList<Domain.Platform>([.. StarterLists.Platforms]),
            new FakeList<WorkType>([.. StarterLists.WorkTypes]),
            new FakeList<SoftwareMedium>([.. StarterLists.Media]),
            new FakeList<OperatingSystemName>([.. StarterLists.OperatingSystems]),
            new FakeList<Condition>(),
            new FakeList<Domain.Location>(),
            new NoOverview(),
            new NoTables(),
            new FakePreferences(),
            new NoExport(),
            new NoImport(),
            new FactFinder(new FakeWeb(), new FakeSearch(), new FakeAi(), _settings),
            new PhotoPreparer(new EmptyHardware(), new NoPhotoResizer()),
            new FakeAi(),
            new NoChat(),
            new NoSearch(),
            new NoSavedQueries(),
            new ModelLibrary(new FakeModelFiles(), new NoModelSource(), new AppSettings(new FakePreferences())),
            new WebSearchKey(new FakeSearch(), _settings),
            _settings,
            _audit,
            new FakeJournals(),
            new NoBackup(),
            new FakeServer(),
            accounts.Accounts,
            accounts.Archive,
            new FakeCertificates(),
            _releases,
            _platform,
            NullLogger<MainViewModel>.Instance);
        var window = new MainWindow { DataContext = main };
        window.Show();
        await main.InitializeAsync();
        main.SelectedTab = 6;
        main.SelectedSettings = 2;
        window.UpdateLayout();
        return (window, main);
    }

    private static T Find<T>(MainWindow window, string view, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<ReferenceListView>().Single(list => list.Name == view)
            .GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
