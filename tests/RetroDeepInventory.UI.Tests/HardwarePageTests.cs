using System.IO.Compression;
using System.Net;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Updates;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Files;
using RetroDeepInventory.Pdf;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Configuration;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI.Tests;

/// <summary>Écran des fiches avec la vraie base et les vrais fichiers, dans un dossier temporaire.</summary>
public sealed class HardwarePageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("retrodeep-ui-").FullName;
    private readonly FakePlatform _platform = new();
    private readonly FakeWeb _web = new();
    private readonly FakeSearch _search = new();
    private readonly FakeAi _ai = new();
    private readonly FakeChat _chat = new();
    private readonly FakeCertificates _certificates = new();
    private readonly FakeModelFiles _models = new();
    private ServiceProvider _services;

    public HardwarePageTests() => _services = CreateServices();

    private ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging()
        .AddApplicationModule()
        .AddSqliteDataModule()
        .AddFilesModule(_folder)
        .AddSingleton<IReleaseSource>(new FakeReleases())
        .AddSingleton<IWebLookup>(_web)
        .AddSingleton<IWebSearch>(_search)
        .AddSingleton<IModelFiles>(_models)
        .AddSingleton<IModelSource>(new NoModelSource())
        .AddSingleton<IAiLookup>(_ai)
        .AddSingleton<IAiChat>(_chat)
        .AddPdfModule()
        .AddSingleton<IWebServer>(new FakeServer())
        .AddSingleton<ICertificateManager>(_certificates)
        .AddUiModule()
        .AddSingleton<IPlatformServices>(_platform)
        .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [AvaloniaFact]
    public async Task User_types_and_saves_a_machine()
    {
        var (window, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Assert.False(page.Editor!.IsDirty);

        window.GetVisualDescendants().OfType<AutoCompleteBox>().Single(box => box.Name == "NameBox")
            .GetVisualDescendants().OfType<TextBox>().Single().Focus();
        window.KeyTextInput("Amiga 500");
        Assert.False(page.CanBrowse);
        window.KeyPressQwerty(PhysicalKey.S, RawInputModifiers.Control);
        await WaitUntilAsync(() => page.Message is not null);

        Assert.Equal(Texts.Get("Hardware_Saved"), page.Message);
        Assert.Equal("Amiga 500", Assert.Single(page.Items).Title);
        Assert.False(page.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task Opening_records_in_turn_changes_nothing()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Condition = editor.Conditions[2];
            editor.Working = HardwareEditorViewModel.WorkingStates[1];
            editor.AddEstimateCommand.Execute(null);
            editor.Estimates[0].Low = 150;
        });
        await AddAsync(page, editor => editor.Name = "Atari 520 ST");
        window.UpdateLayout();

        foreach (var item in page.Items.Concat(page.Items).ToList())
        {
            page.Selected = item;
            await WaitUntilAsync(() => page.Editor?.Id == item.Id);
            window.UpdateLayout();
            Assert.False(page.HasUnsavedChanges);
        }

        page.Selected = page.Items.Single(item => item.Title == "Amiga 500");
        await WaitUntilAsync(() => page.Editor?.Name == "Amiga 500");
        Assert.Equal(page.Editor!.Conditions[2], page.Editor.Condition);
        Assert.Equal(150, page.Editor.Estimates[0].Low);
        Assert.Equal("CHF", page.Editor.Estimates[0].Currency);
    }

    [AvaloniaFact]
    public async Task A_new_family_is_created_only_after_confirmation()
    {
        var (_, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "Oric Atmos";
        page.Editor.Family = "Oric";

        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Format("Hardware_NewFamily", "Oric"), page.Question);
        Assert.Empty(page.Items);

        await page.ConfirmCommand.ExecuteAsync(null);
        Assert.Null(page.Question);
        Assert.Single(page.Items);
        Assert.Contains("Oric", page.Editor!.Suggestions.Families);
    }

    [AvaloniaFact]
    public async Task Choosing_a_known_model_fills_its_sheet()
    {
        var (_, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Manufacturer = "Commodore";
            editor.Processor = "Motorola 68000";
            editor.SerialNumber = "123";
        });

        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "amiga 500";

        Assert.Equal("Commodore", page.Editor.Manufacturer);
        Assert.Equal("Motorola 68000", page.Editor.Processor);
        Assert.Null(page.Editor.SerialNumber);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_duplicate_joins_the_collection_only_when_saved(bool fromTable)
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Processor = "Motorola 68000";
            editor.Location = "Grenier";
            editor.SerialNumber = "123";
            editor.PurchasePrice = 50;
            editor.IsPersonal = true;
        });
        var first = page.Editor!.Id;
        if (fromTable)
        {
            page.ShowsTable = true;
            await WaitUntilAsync(() => page.Table.Rows.Count == 1);
            page.Table.Selected = page.Table.Rows[0];
            await page.EditRowCommand.ExecuteAsync(null);
        }

        page.Editor!.Notes = "En cours";
        Assert.False(page.DuplicateCommand.CanExecute(null));
        await page.CancelCommand.ExecuteAsync(null);

        await page.DuplicateCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Screenshot.Save(window, fromTable ? "dupliquer-liste.png" : "dupliquer.png");
        Assert.Equal(Texts.Get("Hardware_Duplicated"), page.Message);
        Assert.True(page.Editor is { IsNew: true, IsDirty: true, Name: "Amiga 500", Processor: "Motorola 68000", Location: "Grenier", SerialNumber: null, PurchasePrice: null, IsPersonal: true });
        Assert.False(page.DuplicateCommand.CanExecute(null));
        Assert.Single(await _services.GetRequiredService<IHardwareService>().SearchAsync(HardwareKind.Machine, null, TestContext.Current.CancellationToken));

        page.Editor.SerialNumber = "456";
        await page.SaveCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Assert.Equal(Texts.Get("Hardware_Saved"), page.Message);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal((false, "456", fromTable), (page.HasUnsavedChanges, page.Editor.SerialNumber, page.ShowsTable));
        Assert.NotEqual(first, page.Editor.Id);
        if (fromTable)
        {
            Assert.Equal((true, page.Editor.Id), (page.IsEditingRow, page.Table.Selected?.Id));
        }

        await page.DuplicateCommand.ExecuteAsync(null);
        await page.CancelCommand.ExecuteAsync(null);
        Assert.Equal((false, 2), (page.HasEditor, page.Items.Count));
    }

    [AvaloniaFact]
    public async Task Compatibility_is_entered_on_the_peripheral_and_shown_on_the_machine()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Family = "Commodore";
        });
        main.SelectedTab = 2;
        await AddAsync(main.Peripherals, editor =>
        {
            editor.Name = "A1010";
            editor.Manufacturer = "Commodore";
            editor.PeripheralType = "Lecteur de disquettes";
            editor.Connector = "DB-23";
            editor.AddCompatibilityCommand.Execute(null);
            editor.Compatibilities[0].Machine = "amiga 500";
            Assert.Equal("Commodore", editor.Compatibilities[0].Family);
            editor.AddCompatibilityCommand.Execute(null);
            editor.Compatibilities[1].Family = "Commodore";
            editor.Compatibilities[1].Machine = "Amiga 2000";
        });
        window.UpdateLayout();
        Screenshot.Save(window, "peripherique.png");
        Assert.False(main.Peripherals.HasUnsavedChanges);

        // Un modèle absent de la collection est proposé dans la liste de la fiche suivante.
        await main.Peripherals.CreateCommand.ExecuteAsync(null);
        main.Peripherals.Editor!.AddCompatibilityCommand.Execute(null);
        window.UpdateLayout();
        var models = Assert.Single(window.GetVisualDescendants().OfType<AutoCompleteBox>(), box =>
            box.IsEffectivelyVisible && ReferenceEquals(box.ItemsSource, main.Peripherals.Editor.Suggestions.MachineNames));
        Assert.Equal(["Amiga 2000", "Amiga 500"], models.ItemsSource!.Cast<string>());
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<AutoCompleteBox>(), box =>
            box.IsEffectivelyVisible && ReferenceEquals(box.ItemsSource, main.Peripherals.Editor.Suggestions.OperatingSystems));
        await main.Peripherals.CancelCommand.ExecuteAsync(null);

        main.SelectedTab = 1;
        await WaitUntilAsync(() => page.Editor!.HasCompatiblePeripherals);
        Assert.Equal(["Commodore A1010"], page.Editor!.CompatiblePeripherals);
    }

    [AvaloniaFact]
    public async Task The_dashboard_leads_to_the_pages_and_the_records()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        var today = DateTime.Today;
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.PurchasePrice = 120;
            editor.AddLoanCommand.Execute(null);
            editor.Loans[0].Borrower = "Musée Bolo";
            editor.Loans[0].LentOn = today.AddDays(-30);
            editor.Loans[0].DueOn = today.AddDays(-3);
            editor.AddFaultCommand.Execute(null);
            editor.Faults[0].Problem = "Écran noir";
        });
        await AddAsync(page, editor => editor.Name = "Commodore 64");
        main.SelectedTab = 0;
        await WaitUntilAsync(() => main.Overview.Counts[0].Count == 2);
        window.UpdateLayout();
        Screenshot.Save(window, "tableau-de-bord.png");
        var loan = Assert.Single(main.Overview.Sections[0].Rows);
        Assert.True(loan.IsLate);
        Assert.StartsWith("Musée Bolo · en retard depuis le", loan.Detail, StringComparison.Ordinal);
        Assert.Single(main.Overview.Sections[1].Rows);
        Assert.Equal("120 CHF", Assert.Single(main.Overview.Money[1].Amounts));

        await main.Overview.OpenItemCommand.ExecuteAsync(loan);
        Assert.Equal(1, main.SelectedTab);
        Assert.Equal("Amiga 500", page.Editor!.Name);

        // Une saisie en cours n'est pas perdue.
        page.Editor.Name = "Amiga 500 Plus";
        await main.Overview.OpenItemCommand.ExecuteAsync(loan);
        Assert.Equal("Amiga 500 Plus", page.Editor.Name);

        await main.Overview.OpenPageCommand.ExecuteAsync(main.Overview.Counts[2]);
        Assert.Equal(3, main.SelectedTab);
    }

    [AvaloniaFact]
    public async Task A_broken_machine_shows_its_fault_sheet()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Commodore 64";
            Assert.False(editor.ShowsFaults);
            editor.Working = HardwareEditorViewModel.WorkingStates.Single(state => state.Value == WorkingState.NotWorking);
            Assert.True(editor.ShowsFaults);
            editor.AddFaultCommand.Execute(null);
            editor.Faults[0].Problem = "Écran noir au démarrage, le voyant s'allume.";
            editor.Faults[0].Attempts = "Alimentation testée : 5 V corrects.";
        });

        // Une fois réparée, la panne reste dans l'historique.
        page.Editor!.Working = HardwareEditorViewModel.WorkingStates.Single(state => state.Value == WorkingState.Working);
        page.Editor.Faults[0].Solution = "Puce PLA remplacée.";
        page.Editor.Faults[0].IsResolved = true;
        await page.SaveCommand.ExecuteAsync(null);
        Assert.True(page.Editor.ShowsFaults);
        Assert.True(page.Editor.Faults[0].IsResolved);
        page.SearchText = "pla";
        await WaitUntilAsync(() => page.Items.Count == 1);

        window.UpdateLayout();
        window.GetVisualDescendants().OfType<HardwareEditorView>().First()
            .GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 860);
        window.UpdateLayout();
        Screenshot.Save(window, "panne.png");
    }

    [AvaloniaFact]
    public async Task Due_upkeep_is_announced_until_it_is_done()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "ZX81");
        Assert.False(page.HasUpkeepFilter);
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 2000";
            editor.AddUpkeepCommand.Execute(null);
            editor.Upkeeps[0].Task = "Remplacer les condensateurs";
            editor.Upkeeps[0].PlannedOn = DateTime.Today.AddMonths(2);
            editor.AddUpkeepCommand.Execute(null);
            editor.Upkeeps[0].Task = "Retirer la pile";
        });
        Assert.Equal(Texts.Format("Upkeep_Due", 1), page.DueUpkeepLabel);
        page.ShowsDueUpkeep = true;
        await WaitUntilAsync(() => page.Items.Count == 1);
        Assert.Contains(Texts.Format("Upkeep_Next", "Retirer la pile"), page.Items[0].Details, StringComparison.Ordinal);

        window.UpdateLayout();
        window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AddUpkeepButton").BringIntoView(new Rect(0, 0, 10, 400));
        window.UpdateLayout();
        Screenshot.Save(window, "entretien.png");

        page.Editor!.Upkeeps[0].IsDone = true;
        Assert.Equal(DateTime.Today, page.Editor.Upkeeps[0].DoneOn);
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Empty(page.Items);

        // Le filtre reste visible tant qu'il est actif, pour pouvoir le retirer.
        Assert.True(page.HasUpkeepFilter);
        page.ShowsDueUpkeep = false;
        await WaitUntilAsync(() => page.Items.Count == 2);
        Assert.False(page.HasUpkeepFilter);
    }

    [AvaloniaFact]
    public async Task A_loan_starts_with_the_current_condition_and_shows_in_the_list()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Condition = editor.Conditions[3];
            editor.AddLoanCommand.Execute(null);
            Assert.Equal(editor.Condition, editor.Loans[0].ConditionBefore);
            editor.Loans[0].Borrower = "Club rétro";
            editor.Loans[0].Purpose = "Exposition";
        });
        Assert.StartsWith(Texts.Format("Hardware_LentTo", "Club rétro"), page.Items[0].Details, StringComparison.Ordinal);

        window.UpdateLayout();
        window.GetVisualDescendants().OfType<HardwareEditorView>().First()
            .GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 960);
        window.UpdateLayout();
        Screenshot.Save(window, "pret.png");

        page.Editor!.Loans[0].ReturnedOn = DateTime.Today;
        page.Editor.Loans[0].ConditionAfter = page.Editor.Conditions[5];
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(page.Editor.Conditions[5], page.Editor.Loans[0].ConditionAfter);
        Assert.DoesNotContain("Club", page.Items[0].Details, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task A_sold_machine_leaves_the_collection_but_stays_available()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        var editor = page.Editor!;
        editor.IsSold = true;
        Assert.Equal(DateTime.Today, editor.SoldOn);
        editor.SalePrice = 250;
        editor.Buyer = "Dana";
        await page.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Hardware_SavedAsSold"), page.Message);
        Assert.Empty(page.Items);
        page.ShowsSold = true;
        await WaitUntilAsync(() => page.Items.Count == 1);
        Assert.StartsWith(Texts.Get("Hardware_Sold"), page.Items[0].Details, StringComparison.Ordinal);

        window.UpdateLayout();
        window.GetVisualDescendants().OfType<HardwareEditorView>().First()
            .GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 1140);
        window.UpdateLayout();
        Screenshot.Save(window, "vente.png");
    }

    [AvaloniaFact]
    public async Task A_label_is_created_from_a_record_or_from_the_list()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Commodore 64");
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Manufacturer = "Commodore";
            editor.Year = 1987;
        });
        var main = (MainViewModel)window.DataContext!;
        await page.CreateRecordLabelCommand.ExecuteAsync(null);
        Assert.Equal((5, 1), (main.SelectedTab, main.SelectedExchange));
        Assert.Equal("Amiga 500 · Commodore · 1987", Assert.Single(main.Labels.Rows, row => row.IsChosen).Text);
        Assert.Equal("Étiquettes choisies : 1", main.Labels.Count);
        await WaitUntilAsync(() => main.Labels.Rows.Count == 2);
        window.UpdateLayout();
        Screenshot.Save(window, "etiquettes.png");

        main.Labels.Filter = "64";
        Assert.Single(main.Labels.Rows);
        main.Labels.ChooseAllCommand.Execute(null);
        Assert.Equal("Étiquettes choisies : 2", main.Labels.Count);
        main.Labels.Address = "mon mac";
        await main.Labels.CreateCommand.ExecuteAsync(null);
        Assert.StartsWith("Cette adresse", main.Labels.Message, StringComparison.Ordinal);
        main.Labels.Address = "https://mon-mac.local:8443";
        await main.Labels.CreateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Export_Done"), main.Labels.Message);
    }

    [AvaloniaFact]
    public async Task Export_screen_protects_personal_data()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Seller = "Camille";
        });
        var main = (MainViewModel)window.DataContext!;
        main.SelectedTab = 5;
        OpenDatabasePage(window);
        main.Export.ProtectCommand.Execute(null);
        window.UpdateLayout();
        Screenshot.Save(window, "export.png");

        await main.Export.ExportCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Export_Done"), main.Export.Message);
        using var archive = new ZipArchive(new MemoryStream(_platform.CreatedFile!.ToArray()));
        Assert.Equal("collection.db", Assert.Single(archive.Entries).FullName);
    }

    [AvaloniaFact]
    public async Task A_conversation_stays_with_its_record()
    {
        var (window, page) = await OpenAsync();
        var chat = page.Chat;
        await page.CreateCommand.ExecuteAsync(null);
        await chat.OpenCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Chat_SaveFirst"), chat.Message);
        Assert.True(chat.NeedsModel);
        await page.CancelCommand.ExecuteAsync(null);

        await AddAsync(page, editor => editor.Name = "Atari 520 ST");
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Working = HardwareEditorViewModel.WorkingStates[3];
            editor.AddFaultCommand.Execute(null);
            editor.Faults[0].Problem = "Écran vert au démarrage";
            editor.Faults[0].Attempts = "Puces nettoyées";
        });
        _services.GetRequiredService<AppSettings>().AiModel = "qwen";

        await chat.AskAboutFaultCommand.ExecuteAsync(page.Editor!.Faults[0]);
        Assert.True(chat.IsOpen);
        Assert.False(page.ShowsEditor);
        Assert.Contains("Déjà essayé : Puces nettoyées", _chat.Turns[^1].Text, StringComparison.Ordinal);
        Assert.Equal("Vérifie d'abord l'alimentation.", chat.Messages[^1].Text);

        // Entrée envoie la question.
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "QuestionBox" && box.IsEffectivelyVisible).Focus();
        window.KeyTextInput("Une recette de gâteau ?");
        _chat.Topic = "cuisine";
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitUntilAsync(() => !chat.IsBusy && chat.Messages.Count == 4);
        Assert.Equal((Texts.Get("Chat_Refusal"), Texts.Get("Chat_App")), (chat.Messages[^1].Text, chat.Messages[^1].Author));
        window.UpdateLayout();
        Screenshot.Save(window, "chat.png");

        // Une réponse arrêtée est gardée. Un échec rend la question.
        _chat.Topic = "informatique";
        _chat.IsEndless = true;
        chat.Input = "Et ensuite ?";
        var sending = chat.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => chat.Messages.Count == 6);
        chat.StopCommand.Execute(null);
        await sending;
        Assert.Equal("Vérifie d'abord […]", chat.Messages[^1].Text);
        _chat.Problem = LookupProblem.Unreachable;
        chat.Input = "Perdu ?";
        await chat.SendCommand.ExecuteAsync(null);
        Assert.Equal(("Perdu ?", Texts.Get("Ai_Unreachable"), 6), (chat.Input, chat.Message, chat.Messages.Count));

        page.Selected = page.Items.Single(item => item.Title == "Atari 520 ST");
        await WaitUntilAsync(() => page.Editor?.Name == "Atari 520 ST");
        Assert.False(chat.IsOpen);
        await chat.OpenCommand.ExecuteAsync(null);
        Assert.Empty(chat.Conversations);
        Assert.Null(chat.Input);

        page.Selected = page.Items.Single(item => item.Title == "Amiga 500");
        await WaitUntilAsync(() => page.Editor?.Name == "Amiga 500");
        await chat.OpenCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => chat.Messages.Count == 6);
        chat.NewTitle = "Écran vert";
        await chat.RenameCommand.ExecuteAsync(null);
        Assert.Equal("Écran vert", Assert.Single(chat.Conversations).Title);
        Assert.Equal(6, chat.Messages.Count);
        await chat.DeleteCommand.ExecuteAsync(null);
        Assert.Empty(chat.Conversations);
        Assert.Empty(chat.Messages);
        chat.CloseCommand.Execute(null);
        Assert.True(page.ShowsEditor);
    }

    [AvaloniaFact]
    public async Task An_msx_cartridge_tells_its_sound_chip_and_megarom()
    {
        var (window, _) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        main.SelectedTab = 3;
        await AddAsync(main.Software, editor =>
        {
            editor.Name = "Nemesis 2";
            editor.Manufacturer = "Konami";
            editor.Medium = "Cartouche";
            Assert.False(editor.IsMsxCartridge);
            editor.Platform = "MSX";
            Assert.True(editor.IsMsxCartridge);
            editor.HasSccChip = true;
            editor.IsMegaRom = true;
            Assert.Null(editor.IsOriginalCopy!.Value);
            editor.IsOriginalCopy = HardwareEditorViewModel.YesOrNo[1];
        });
        var editor = main.Software.Editor!;
        Assert.Equal((true, true, true), (editor.IsMsxCartridge, editor.HasSccChip, editor.IsMegaRom));
        Assert.True(editor.IsOriginalCopy!.Value);
        window.UpdateLayout();
        Assert.Single(window.GetVisualDescendants().OfType<Control>(), control => control.Name == "MsxField" && control.IsEffectivelyVisible);
        window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == "OriginalCopyBox" && control.IsEffectivelyVisible).BringIntoView();
        window.UpdateLayout();
        Screenshot.Save(window, "cartouche-msx.png");

        editor.Medium = "Cassette";
        Assert.False(editor.IsMsxCartridge);
        editor.Medium = "Cartouche";
        Assert.False(main.Software.HasUnsavedChanges);

        // Même nom, autre plate-forme : une autre fiche, sans les données de la première.
        await AddAsync(main.Software, editor =>
        {
            editor.Name = "Nemesis 2";
            editor.Platform = "Commodore 64";
            Assert.Null(editor.Year);
            editor.Medium = "Cassette";
        });
        Assert.Equal(2, main.Software.Items.Count);
        await main.Software.CreateCommand.ExecuteAsync(null);
        main.Software.Editor!.Name = "Nemesis 2";
        Assert.Null(main.Software.Editor.Manufacturer);
        main.Software.Editor.Platform = "MSX";
        Assert.Equal("Konami", main.Software.Editor.Manufacturer);
    }

    [AvaloniaFact]
    public async Task A_program_appears_on_its_machine()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        main.SelectedTab = 3;
        await AddAsync(main.Software, editor =>
        {
            editor.Name = "Defender of the Crown";
            editor.Manufacturer = "Electronic Arts";
            editor.Year = 1986;
            editor.SoftwareType = "Jeu";
            editor.SoftwareGenre = "Aventure";
            editor.Medium = "Disquette 3 pouces";
            Assert.Contains("Amstrad CPC données, 178 Ko par face", editor.MediumFormats);
            editor.Medium = "Disquette 3,5 pouces";
            Assert.DoesNotContain("Amstrad CPC données, 178 Ko par face", editor.MediumFormats);
            Assert.Contains("Atari ST double face, 720 Ko", editor.MediumFormats);
            editor.MediumFormat = editor.MediumFormats[0];
            editor.MediumCount = 2;
            editor.SoftwareVersion = "1.0";
            editor.SoftwareLanguage = "Français";
            editor.HasOriginalBox = true;
            editor.AddCompatibilityCommand.Execute(null);
            editor.Compatibilities[0].Machine = "Amiga 500";
            editor.Compatibilities[0].OperatingSystem = "AmigaOS";
            editor.Compatibilities[0].Note = "512 Ko au minimum";
            editor.AddCompatibilityCommand.Execute(null);
            editor.Compatibilities[1].OperatingSystem = "MS-DOS 3.3";
            editor.AddAccessoryCommand.Execute(null);
            editor.Accessories[0].Name = "Manuel";
        });
        window.UpdateLayout();
        Assert.Equal("Jeu · Aventure · Amiga 500, MS-DOS 3.3 · 2 x Disquette 3,5 pouces", Assert.Single(main.Software.Items).Details);
        Assert.Equal(["AmigaOS", "MS-DOS 3.3"], main.Software.Editor!.Compatibilities.Select(row => row.OperatingSystem));
        Assert.Equal(2, window.GetVisualDescendants().OfType<AutoCompleteBox>().Count(box =>
            box.IsEffectivelyVisible && ReferenceEquals(box.ItemsSource, main.Software.Editor.Suggestions.OperatingSystems)));
        Assert.Equal((2, "Amiga double densité, 880 Ko"), (main.Software.Editor!.MediumCount, main.Software.Editor.MediumFormat));
        window.GetVisualDescendants().OfType<HardwareEditorView>().Single(view => view.IsEffectivelyVisible)
            .GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 430);
        window.UpdateLayout();
        Screenshot.Save(window, "logiciel.png");

        main.SelectedTab = 1;
        await WaitUntilAsync(() => page.Editor is { HasCompatibleSoftware: true });
        Assert.Equal("Defender of the Crown", Assert.Single(page.Editor!.CompatibleSoftware));
    }

    [AvaloniaFact]
    public async Task A_magazine_appears_on_its_machine()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        main.SelectedTab = 4;
        await AddAsync(main.Works, editor =>
        {
            Assert.False(editor.ShowsMissingParts);
            editor.Name = "Joystick";
            editor.Manufacturer = "Commodore";
            editor.WorkType = "Magazine";
            editor.Edition = "N° 12";
            editor.PageCount = 148;
            editor.WorkFormat = HardwareEditorViewModel.WorkFormats[1];
            editor.Condition = editor.Conditions[2];
            editor.IsComplete = HardwareEditorViewModel.YesOrNo[2];
            Assert.True(editor.ShowsMissingParts);
            editor.MissingParts = "Le poster central";
            editor.Languages[0].IsChosen = true;
            editor.OtherLanguages = "Breton";
            editor.AddCompatibilityCommand.Execute(null);
            editor.Compatibilities[0].Machine = "Amiga 500";
        });
        window.UpdateLayout();
        Screenshot.Save(window, "ouvrage.png");
        window.GetVisualDescendants().OfType<HardwareEditorView>().Single(view => view.IsEffectivelyVisible)
            .GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 620);
        window.UpdateLayout();
        Screenshot.Save(window, "ouvrage-exemplaire.png");
        var saved = main.Works.Editor!;
        Assert.False(main.Works.HasUnsavedChanges);
        Assert.Equal(("Le poster central", 148m), (saved.MissingParts, saved.PageCount));
        Assert.True(saved.Languages[0].IsChosen && saved.Languages.Single(language => language.Name == "Breton").IsChosen);
        Assert.Contains("N° 12", Assert.Single(main.Works.Items).Details, StringComparison.Ordinal);

        saved.WorkFormat = HardwareEditorViewModel.WorkFormats[2];
        Assert.False(saved.ShowsCondition);
        saved.Languages[0].IsChosen = false;
        Assert.True(main.Works.HasUnsavedChanges);
        await main.Works.SaveCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => !main.Works.HasUnsavedChanges);
        Assert.Null(main.Works.Editor!.Condition?.Value);

        main.SelectedTab = 1;
        await WaitUntilAsync(() => page.Editor is { HasRelatedWorks: true });
        Assert.Contains("Joystick", Assert.Single(page.Editor!.RelatedWorks), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task A_chosen_suggestion_survives_saving_and_changing_record()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Autre");
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "V-20";
        window.UpdateLayout();
        var box = window.GetVisualDescendants().OfType<AutoCompleteBox>()
            .Single(box => box.IsEffectivelyVisible && ReferenceEquals(box.ItemsSource, page.Editor.Suggestions.Families));
        // La flèche montre toute la liste, même si le champ est rempli.
        var arrow = Assert.Single(box.GetVisualDescendants().OfType<Button>(), button => button.IsEffectivelyVisible);
        page.Editor.Family = "MSX";
        arrow.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await WaitUntilAsync(() => box.IsDropDownOpen);
        window.UpdateLayout();
        Assert.Equal(page.Editor.Suggestions.Families.Count, box.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>().Single()
            .Child!.GetVisualDescendants().OfType<ListBox>().Single().ItemCount);
        Screenshot.Save(window, "liste-deroulante.png");
        arrow.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.False(box.IsDropDownOpen);
        page.Editor.Family = null;

        box.GetVisualDescendants().OfType<TextBox>().Single().Focus();
        window.KeyTextInput("M");
        await WaitUntilAsync(() => box.IsDropDownOpen);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        var chosen = page.Editor.Family;
        Assert.True(chosen?.Length > 1);

        await page.SaveCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Assert.Equal(chosen, page.Editor.Family);
        Assert.False(page.HasUnsavedChanges);

        page.Selected = page.Items.Single(item => item.Title == "Autre");
        await WaitUntilAsync(() => page.Editor?.Name == "Autre");
        window.UpdateLayout();
        Assert.Null(page.Editor.Family);
        Assert.False(page.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task Internet_is_asked_first_and_fills_only_accepted_values()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "V-20";
            editor.Manufacturer = "Canon";
            editor.Memory = "32 Ko";
        });
        _web.Pages.Add(new WebPage("en", "Canon V-20", new Uri("https://en.wikipedia.org/wiki/Canon_V-20"), true));
        _web.Facts[FactField.Processor] = "NEC 780C @ 3.25 MHz";
        _web.Facts[FactField.Memory] = "64 Ko";
        _web.Facts[FactField.Year] = "1983";
        _web.Facts[FactField.Manufacturer] = "Canon";

        await page.Fill.FillFromWebCommand.ExecuteAsync(null);
        Assert.True(page.Fill.AsksForInternet);
        Assert.Equal(0, _web.Calls);

        await page.Fill.AllowInternetCommand.ExecuteAsync(null);
        Assert.Equal([FactField.Processor, FactField.Memory, FactField.Year], page.Fill.Proposals.Select(row => row.Field));
        Assert.Equal([true, false, true], page.Fill.Proposals.Select(row => row.IsChosen));
        Assert.False(page.HasUnsavedChanges);
        window.UpdateLayout();
        Screenshot.Save(window, "remplir.png");

        page.Fill.ApplyCommand.Execute(null);
        Assert.Equal(("NEC 780C @ 3.25 MHz", "32 Ko", 1983m), (page.Editor!.Processor, page.Editor.Memory, page.Editor.Year));
        Assert.True(page.HasUnsavedChanges);
        Assert.False(page.Fill.HasProposals);

        _web.Problem = LookupProblem.Unreachable;
        await page.Fill.FillFromWebCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Fill_Unreachable"), page.Fill.Message);
        Assert.False(page.Fill.IsBusy);
    }

    [AvaloniaFact]
    public async Task Ai_needs_a_model_and_a_late_answer_never_reaches_another_record()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        await AddAsync(page, editor => editor.Name = "V-20");

        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.True(page.Fill.AsksForAi);
        page.Fill.ShowAiSettingsCommand.Execute(null);
        main.Settings.Server = SettingsViewModel.Servers.First(server => server.Value == AppSettings.LmStudioAddress);
        await main.Settings.FindModelsCommand.ExecuteAsync(null);
        window.UpdateLayout();
        main.Settings.Model = "qwen";
        window.UpdateLayout();
        Screenshot.Save(window, "configuration-ia.png");
        main.SelectedSettings = 0;
        window.UpdateLayout();
        Screenshot.Save(window, "configuration.png");
        main.SelectedTab = 1;

        var asked = page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.True(page.Fill.IsBusy);
        Assert.Null(_ai.Article);
        page.Selected = page.Items.Single(item => item.Title == "Amiga 500");
        await WaitUntilAsync(() => page.Editor?.Name == "Amiga 500");
        _ai.Answer.SetResult(new FactSheet(new Dictionary<FactField, string> { [FactField.Processor] = "Z80" }));
        await asked;
        Assert.False(page.Fill.HasProposals);
        Assert.False(page.Fill.IsBusy);

        main.Settings.AllowsInternet = true;
        _web.Pages.Add(new WebPage("en", "Amiga 500", new Uri("https://en.wikipedia.org/wiki/Amiga_500"), true));
        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.Equal("Texte de l'article", _ai.Article);
        Assert.Equal("Z80", Assert.Single(page.Fill.Proposals).Proposed);
        Assert.Equal(Texts.Get("Fill_FromArticle"), page.Fill.Message);
    }

    [AvaloniaFact]
    public async Task An_item_unknown_to_the_ai_is_said_and_the_ai_reads_the_record()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor =>
        {
            editor.Name = "PB-300";
            editor.Manufacturer = "Casio";
            editor.Processor = " HD61913 ";
        });
        main.Settings.Server = SettingsViewModel.Servers.First(server => server.Value == AppSettings.LmStudioAddress);
        await main.Settings.FindModelsCommand.ExecuteAsync(null);
        window.UpdateLayout();
        main.Settings.Model = "qwen";
        _ai.Answer.SetResult(new FactSheet(new Dictionary<FactField, string>()) { IsUnknown = true });

        await page.Fill.FillFromAiCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Fill_Unknown"), page.Fill.Message);
        Assert.False(page.Fill.HasProposals);
        Assert.Equal(("Casio", "HD61913"), (_ai.Known![FactField.Manufacturer], _ai.Known[FactField.Processor]));
    }

    [AvaloniaFact]
    public async Task Doubtful_values_are_not_chosen_in_advance()
    {
        var (_, page) = await OpenAsync();
        var settings = _services.GetRequiredService<AppSettings>();
        await AddAsync(page, editor => editor.Name = "Opposing Force");
        (settings.AiAddress, settings.AiModel) = (AppSettings.LmStudioAddress, "qwen");
        _ai.Answer.SetResult(new FactSheet(new Dictionary<FactField, string> { [FactField.Year] = "1999" }) { IsUncertain = true });

        await page.Fill.FillFromAiCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Fill_Uncertain"), page.Fill.Message);
        Assert.False(Assert.Single(page.Fill.Proposals).IsChosen);
    }

    [AvaloniaFact]
    public async Task The_ai_reads_the_chosen_photo_before_it_is_saved()
    {
        var (window, page) = await OpenAsync();
        var settings = _services.GetRequiredService<AppSettings>();
        await AddAsync(page, editor => editor.Name = "Opposing Force");
        _platform.FilesToPick = [Photo("face.png"), Photo("dos.png")];
        await page.AddPhotosCommand.ExecuteAsync(null);
        Assert.Empty(page.Fill.Photos);

        (settings.SendsPhoto, settings.AiAddress, settings.AiModel) = (true, AppSettings.LmStudioAddress, "qwen");
        page.Fill.RefreshPhotos();
        window.UpdateLayout();
        Assert.Equal([Texts.Get("Hardware_MainPhoto"), "face.png", "dos.png", Texts.Get("Fill_NoPhoto")], page.Fill.Photos.Select(photo => photo.Label));
        Screenshot.Save(window, "photo-ia.png");

        _ai.Seen = new FactSheet(new Dictionary<FactField, string> { [FactField.Year] = "1999" }) { FromPhoto = [FactField.Year] };
        _ai.Answer.SetResult(new FactSheet(new Dictionary<FactField, string> { [FactField.Year] = "2001", [FactField.Processor] = "Z80" }) { IsUncertain = true });
        await page.Fill.FillFromAiCommand.ExecuteAsync(null);

        // La photo l'emporte sur la mémoire, et seule sa valeur est cochée d'avance.
        Assert.Equal([("1999", true), ("Z80", false)], page.Fill.Proposals.Select(row => (row.Proposed, row.IsChosen)));
        Assert.Equal("1999", _ai.Known![FactField.Year]);
        Assert.Single(_ai.Photos);

        page.Fill.Photo = page.Fill.Photos[^1];
        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.Single(_ai.Photos);
    }

    [AvaloniaFact]
    public async Task Without_an_article_the_ai_reads_pages_that_name_the_item()
    {
        var (window, page) = await OpenAsync();
        var settings = _services.GetRequiredService<AppSettings>();
        await AddAsync(page, editor =>
        {
            editor.Name = "PB-300";
            editor.Manufacturer = "Casio";
            editor.Location = "Cave secrète";
        });
        (settings.AllowsInternet, settings.WebSearchKey, settings.AiAddress, settings.AiModel) = (true, "tvly-essai", AppSettings.LmStudioAddress, "qwen");
        _search.Pages.Add(new FoundPage("Casio PB-3000", new Uri("https://voisin.test/"), "Un autre modèle."));
        _search.Pages.Add(new FoundPage("Pocket computers", new Uri("https://www.pocket.test/pb300"), "Le PB 300 date de 1983."));
        _ai.Answer.SetResult(new FactSheet(new Dictionary<FactField, string> { [FactField.Year] = "1983" }));

        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Screenshot.Save(window, "remplir-tavily.png");

        Assert.Equal(Texts.Get("Fill_FromPages"), page.Fill.Message);
        Assert.Equal("www.pocket.test", Assert.Single(page.Fill.Sources).Host);
        Assert.Contains("1983", _ai.Article, StringComparison.Ordinal);
        Assert.DoesNotContain("Un autre", _ai.Article, StringComparison.Ordinal);
        var (_, words) = Assert.Single(_search.Received);
        Assert.StartsWith("Casio PB-300 ", words, StringComparison.Ordinal);
        Assert.DoesNotContain("Cave", words, StringComparison.Ordinal);

        _search.Problem = LookupProblem.NoCredit;
        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.Null(_ai.Article);
        Assert.Empty(page.Fill.Sources);
        Assert.Equal($"{Texts.Get("WebSearch_NoCredit")} {Texts.Get("Fill_FromMemory")}", page.Fill.Message);

        // Un article de Wikipédia suffit : la recherche ne coûte rien.
        _web.Pages.Add(new WebPage("en", "Casio PB-300", new Uri("https://en.wikipedia.org/wiki/PB-300"), true));
        await page.Fill.FillFromAiCommand.ExecuteAsync(null);
        Assert.Equal(2, _search.Received.Count);
        Assert.Equal(Texts.Get("Fill_FromArticle"), page.Fill.Message);
    }

    [AvaloniaFact]
    public async Task The_list_sorts_resizes_and_remembers_its_columns()
    {
        var (window, page) = await OpenAsync();
        foreach (var (name, year) in new[] { ("Amiga 500", 1987), ("Commodore 64", 1982), ("ZX81", 1981) })
        {
            await AddAsync(page, editor =>
            {
                editor.Name = name;
                editor.Year = year;
                editor.Location = "Salon";
            });
        }

        page.ShowsTable = true;
        await WaitUntilAsync(() => page.Table.Rows.Count == 3);
        page.Table.Choices.Single(choice => choice.Column == TableColumn.Processor).IsChosen = true;
        page.Table.Choices.Single(choice => choice.Column == TableColumn.Family).IsChosen = false;
        window.UpdateLayout();
        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(grid => grid.IsEffectivelyVisible);

        // Le bord droit du titre « Nom » est tiré de 60 pixels.
        var header = Header(TableColumn.Name);
        var before = grid.Columns[0].ActualWidth;
        var edge = header.TranslatePoint(new Point(header.Bounds.Width - 2, header.Bounds.Height / 2), window)!.Value;
        window.MouseMove(edge);
        window.MouseDown(edge, MouseButton.Left);
        window.MouseMove(edge + new Point(60, 0), RawInputModifiers.LeftMouseButton);
        window.MouseUp(edge + new Point(60, 0), MouseButton.Left);
        window.UpdateLayout();
        Assert.Equal(before + 60, grid.Columns[0].ActualWidth);
        Assert.Equal(before + 60, page.Table.Columns[0].Width);

        var yearHeader = Header(TableColumn.Year);
        var middle = yearHeader.TranslatePoint(new Point(20, yearHeader.Bounds.Height / 2), window)!.Value;
        window.MouseMove(middle);
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        window.UpdateLayout();
        Assert.Equal(["1981", "1982", "1987"], grid.GetVisualDescendants().OfType<DataGridRow>()
            .Where(row => row.IsVisible).OrderBy(row => row.Bounds.Y)
            .Select(row => ((TableRow)row.DataContext!).Cells[TableColumn.Year]!.ToString()));
        Screenshot.Save(window, "liste.png");

        var reopened = new HardwareTableViewModel(
            HardwareKind.Machine, _services.GetRequiredService<ITableExchange>(), _services.GetRequiredService<IPreferences>());
        Assert.Equal(page.Table.Columns, reopened.Columns);
        Assert.Contains(reopened.Columns, column => column.Column == TableColumn.Processor);
        Assert.DoesNotContain(reopened.Columns, column => column.Column == TableColumn.Family);

        page.Table.Selected = page.Table.Rows.Single(row => (string?)row.Cells[TableColumn.Name] == "ZX81");
        grid.Focus();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitUntilAsync(() => page.Editor?.Name == "ZX81" && page.IsEditingRow);
        Assert.True(page.ShowsTable);

        DataGridColumnHeader Header(TableColumn column) => grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .Single(item => item.Content as string == TableLabels.ColumnLabel(column, HardwareKind.Machine));
    }

    [AvaloniaFact]
    public async Task The_selected_row_is_edited_beside_the_list()
    {
        var (window, page) = await OpenAsync();
        foreach (var name in new[] { "Amiga 500", "Commodore 64", "ZX81" })
        {
            await AddAsync(page, editor => editor.Name = name);
        }

        page.ShowsTable = true;
        await WaitUntilAsync(() => page.Table.Rows.Count == 3);
        Assert.False(page.ShowsPane);
        Assert.False(page.EditRowCommand.CanExecute(null));

        Select("Commodore 64");
        Assert.False(page.ShowsPane);
        await page.EditRowCommand.ExecuteAsync(null);
        Assert.True(page is { ShowsTable: true, ShowsPane: true, Editor.Name: "Commodore 64" });

        // Une autre ligne remplace la fiche, sauf pendant une saisie.
        Select("ZX81");
        await WaitUntilAsync(() => page.Editor?.Name == "ZX81");
        page.Editor!.Location = "Grenier";
        window.UpdateLayout();
        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(grid => grid.IsEffectivelyVisible);
        Assert.False(grid.IsEffectivelyEnabled);
        Assert.False(page.CloseRowCommand.CanExecute(null));
        Screenshot.Save(window, "liste-modifier.png");

        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Hardware_Saved"), page.Message);
        Assert.True(page is { ShowsTable: true, IsEditingRow: true, Editor.Name: "ZX81" });
        Assert.Equal("Grenier", page.Table.Selected?.Cells[TableColumn.Location]);
        Assert.True(grid.IsEffectivelyEnabled);

        page.CloseRowCommand.Execute(null);
        window.UpdateLayout();
        Assert.False(page.ShowsPane);
        Assert.True(grid.Bounds.Width > 1000);

        // Un objet supprimé referme sa fiche.
        await page.EditRowCommand.ExecuteAsync(null);
        page.AskDeleteCommand.Execute(null);
        await page.ConfirmCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => page.Table.Rows.Count == 2 && !page.IsEditingRow);
        Assert.Equal(Texts.Get("Hardware_Deleted"), page.Message);

        // La vue Fiches montre l'objet modifié en dernier.
        Select("Amiga 500");
        await page.EditRowCommand.ExecuteAsync(null);
        page.ShowsTable = false;
        await WaitUntilAsync(() => page.Selected?.Title == "Amiga 500");
        Assert.False(page.IsEditingRow);

        void Select(string name) =>
            page.Table.Selected = page.Table.Rows.Single(row => (string?)row.Cells[TableColumn.Name] == name);
    }

    [AvaloniaFact]
    public async Task The_list_shows_the_main_photo_first_when_chosen()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "ZX81";
        _platform.FilesToPick = [Photo("face.png")];
        await page.AddPhotosCommand.ExecuteAsync(null);
        await page.SaveCommand.ExecuteAsync(null);

        page.ShowsTable = true;
        await WaitUntilAsync(() => page.Table.Rows.Count == 2);
        window.UpdateLayout();
        var grid = window.GetVisualDescendants().OfType<DataGrid>().Single(grid => grid.IsEffectivelyVisible);
        Assert.False(page.Table.ShowsPhoto);
        Assert.DoesNotContain(grid.Columns, column => column is DataGridTemplateColumn);
        var columns = page.Table.Columns;

        page.Table.ShowsPhoto = true;
        window.UpdateLayout();
        Assert.IsType<DataGridTemplateColumn>(grid.Columns[0]);
        await WaitUntilAsync(() => PhotoOf("ZX81").Source is not null);
        Assert.Null(PhotoOf("Amiga 500").Source);
        Screenshot.Save(window, "liste-photo.png");

        // Un clic sur la photo la montre en grand, un double-clic aussi, sans ouvrir la fiche.
        Click(1);
        await WaitUntilAsync(() => page.LargePhoto is not null);
        window.UpdateLayout();
        Assert.Equal("ZX81", page.LargePhotoTitle);
        Assert.Equal(new PixelSize(64, 48), page.LargePhoto!.PixelSize);
        Screenshot.Save(window, "photo-en-grand.png");
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Null(page.LargePhoto);

        Click(2);
        await WaitUntilAsync(() => page.LargePhoto is not null);
        Assert.False(page.IsEditingRow);
        window.UpdateLayout();
        window.MouseDown(new Point(600, 600), MouseButton.Left);
        window.MouseUp(new Point(600, 600), MouseButton.Left);
        Assert.Null(page.LargePhoto);

        page.Table.Selected = page.Table.Rows.Single(row => row.MainPhoto is not null);
        grid.Focus();
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        await WaitUntilAsync(() => page.LargePhoto is not null);
        page.CloseLargePhotoCommand.Execute(null);

        // Une colonne glissée tout à gauche reste derrière la photo.
        var header = grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .Single(item => item.Content as string == TableLabels.ColumnLabel(TableColumn.Year, HardwareKind.Machine));
        var start = header.TranslatePoint(new Point(header.Bounds.Width / 2, header.Bounds.Height / 2), window)!.Value;
        var end = grid.TranslatePoint(new Point(5, header.Bounds.Height / 2), window)!.Value;
        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start - new Point(30, 0), RawInputModifiers.LeftMouseButton);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        window.MouseUp(end, MouseButton.Left);
        window.UpdateLayout();
        Assert.Equal(0, grid.Columns.Single(column => column is DataGridTemplateColumn).DisplayIndex);
        Assert.Equal(columns.Count, page.Table.Columns.Count);

        var reopened = new HardwareTableViewModel(
            HardwareKind.Machine, _services.GetRequiredService<ITableExchange>(), _services.GetRequiredService<IPreferences>());
        Assert.True(reopened.ShowsPhoto);
        Assert.Equal(page.Table.Columns, reopened.Columns);

        page.Table.ResetColumnsCommand.Execute(null);
        window.UpdateLayout();
        Assert.False(page.Table.ShowsPhoto);
        Assert.Equal(columns, page.Table.Columns);
        Assert.DoesNotContain(grid.Columns, column => column is DataGridTemplateColumn);

        void Click(int count)
        {
            var photo = PhotoOf("ZX81");
            var place = photo.TranslatePoint(new Point(photo.Bounds.Width / 2, photo.Bounds.Height / 2), window)!.Value;
            for (var index = 0; index < count; index++)
            {
                window.MouseDown(place, MouseButton.Left);
                window.MouseUp(place, MouseButton.Left);
            }
        }

        Image PhotoOf(string name) => grid.GetVisualDescendants().OfType<Image>()
            .Single(image => image.IsEffectivelyVisible && image.DataContext is TableRow row && (string?)row.Cells[TableColumn.Name] == name);
    }

    [AvaloniaFact]
    public async Task The_open_record_is_exported_once_saved()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Seller = "Camille";
            editor.AddLoanCommand.Execute(null);
            editor.Loans[0].Borrower = "Club rétro";
        });

        page.Editor!.Notes = "Pas encore enregistré";
        Assert.False(page.CanExportRecord);
        await page.CancelCommand.ExecuteAsync(null);
        Assert.True(page.CanExportRecord);

        await page.ExportRecordCommand.ExecuteAsync(null);
        Assert.StartsWith("%PDF-", Encoding.Latin1.GetString(_platform.CreatedFile!.ToArray()), StringComparison.Ordinal);

        page.RecordFormat = HardwarePageViewModel.RecordFormats.Single(format => format.Value == TableFormat.Html);
        await page.ExportRecordCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Export_Done"), page.Message);
        Assert.Contains("Club rétro", WebUtility.HtmlDecode(Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray())), StringComparison.Ordinal);

        window.UpdateLayout();
        var button = window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "ExportRecordButton" && button.IsEffectivelyVisible);
        button.Flyout!.ShowAt(button);
        window.UpdateLayout();
        Screenshot.Save(window, "export-fiche.png");

        page.RecordWithoutPersonalData = true;
        await page.ExportRecordCommand.ExecuteAsync(null);
        var shared = Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray());
        Assert.Contains("Amiga 500", shared, StringComparison.Ordinal);
        Assert.DoesNotContain("Club", shared, StringComparison.Ordinal);
        Assert.DoesNotContain("Camille", shared, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task A_personal_record_is_held_back_until_it_is_chosen()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Commodore 64");
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.IsPersonal = true;
        });
        window.UpdateLayout();
        Screenshot.Save(window, "fiche-personnelle.png");
        page.RecordWithoutPersonalData = true;
        Assert.True(page.IsRecordHeldBack);
        await page.ExportRecordCommand.ExecuteAsync(null);
        Assert.Null(_platform.CreatedFile);
        page.RecordWithoutPersonalData = false;
        await page.ExportRecordCommand.ExecuteAsync(null);
        Assert.NotNull(_platform.CreatedFile);

        var main = (MainViewModel)window.DataContext!;
        main.Tables.Format = TablesViewModel.Formats[2];
        await main.Tables.ExportCommand.ExecuteAsync(null);
        Assert.DoesNotContain("Amiga 500", Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray()), StringComparison.Ordinal);
        Assert.EndsWith("Fiches personnelles laissées de côté : 1.", main.Tables.ExportMessage, StringComparison.Ordinal);
        main.SelectedTab = 5;
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "PersonalRecordsCheck").BringIntoView();
        window.UpdateLayout();
        Screenshot.Save(window, "tableaux-fiches-personnelles.png");
        main.Tables.IncludesPersonal = true;
        await main.Tables.ExportCommand.ExecuteAsync(null);
        Assert.Contains("Amiga 500", Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray()), StringComparison.Ordinal);

        await main.Labels.RefreshAsync();
        main.Labels.ChooseAllCommand.Execute(null);
        Assert.Equal("Commodore 64", Assert.Single(main.Labels.Rows, row => row.IsChosen).Text);
        main.Labels.Rows.Single(row => row.Row.IsPersonal).IsChosen = true;
        Assert.Equal("Étiquettes choisies : 2", main.Labels.Count);
    }

    [AvaloniaFact]
    public async Task A_table_can_be_exported_corrected_and_imported()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor =>
        {
            editor.Name = "Amiga 500";
            editor.Seller = "Camille";
        });
        var tables = main.Tables;
        main.SelectedTab = 5;
        window.UpdateLayout();
        Screenshot.Save(window, "tableaux.png");

        tables.ChooseNoneCommand.Execute(null);
        await tables.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Table_NoColumn"), tables.ExportMessage);

        tables.ChooseWithoutPersonalDataCommand.Execute(null);
        tables.Format = TablesViewModel.Formats[2];
        await tables.ExportCommand.ExecuteAsync(null);
        var csv = Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray());
        Assert.Contains("Amiga 500", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("Camille", csv, StringComparison.Ordinal);

        _platform.ArchiveToPick = Csv("Nom;Année de sortie;Couleur\r\nOric Atmos;1984;noir\r\nZX81;hier;noir\r\n");
        await tables.ChooseFileCommand.ExecuteAsync(null);
        Assert.Null(tables.Question);
        Assert.Contains(Texts.Format("Table_InvalidValue", 3, "Année de sortie", "hier"), tables.ImportMessage, StringComparison.Ordinal);

        _platform.ArchiveToPick = Csv("Nom;Année de sortie;Couleur\r\nOric Atmos;1984;noir\r\nZX81;1981;noir\r\n");
        await tables.ChooseFileCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Format("Table_IgnoredColumns", "Couleur"), tables.ImportMessage);
        Assert.Single(page.Items);
        await tables.ConfirmImportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Format("Table_Imported", 2), tables.ImportMessage);
        Assert.Equal(["Amiga 500", "Oric Atmos", "ZX81"], page.Items.Select(item => item.Title));
    }

    [AvaloniaFact]
    public async Task All_tables_are_exported_in_one_file()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        var main = (MainViewModel)window.DataContext!;
        var tables = main.Tables;
        main.SelectedTab = 5;
        tables.Format = TablesViewModel.Formats[2];
        window.UpdateLayout();
        var view = window.GetVisualDescendants().OfType<TablesView>().Single();
        var lists = view.GetVisualDescendants().OfType<ComboBox>().ToList();

        // Le choix se fait dans la liste déroulante. Un CSV contient un seul tableau : le format redevient Excel.
        lists[0].SelectedItem = lists[0].Items[^1];
        window.UpdateLayout();
        Assert.Equal("Tous les tableaux", tables.Kind.Label);
        Assert.Equal([TableFormat.Excel, TableFormat.OpenDocument, TableFormat.Html], tables.AvailableFormats.Select(format => format.Value));
        Assert.Equal(TableFormat.Excel, tables.Format.Value);
        Assert.Equal(tables.Format, lists[1].SelectedItem);
        Assert.False(view.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "ImportPanel").IsVisible);
        Screenshot.Save(window, "tous-les-tableaux.png");

        lists[1].SelectedItem = lists[1].Items[^1];
        foreach (var row in tables.Groups.Single(group => group.Kind == HardwareKind.Peripheral).Rows)
        {
            row.IsChosen = false;
        }

        await tables.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Export_Done"), tables.ExportMessage);
        var html = Encoding.UTF8.GetString(_platform.CreatedFile!.ToArray());
        Assert.Contains("<h1>Tous les tableaux</h1>", html, StringComparison.Ordinal);
        Assert.Contains("Amiga 500", html, StringComparison.Ordinal);
        Assert.Contains(">Ouvrages</h2>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("riphériques</h2>", html, StringComparison.Ordinal);

        tables.ChooseNoneCommand.Execute(null);
        await tables.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Table_NoColumn"), tables.ExportMessage);

        // Revenir à un seul tableau garde le format et rend tous les autres.
        lists[0].SelectedItem = lists[0].Items[0];
        window.UpdateLayout();
        Assert.Equal(TableFormat.Html, tables.Format.Value);
        Assert.Equal(tables.Format, lists[1].SelectedItem);
        Assert.Equal(5, lists[1].ItemCount);
    }

    [AvaloniaFact]
    public async Task Another_database_can_be_created_opened_and_moved()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        var first = main.Collection.Paths.Database;

        _platform.PathToPick = Path.Combine(_folder, "ailleurs.db");
        await main.Collection.CreateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Storage_Created"), main.Collection.Message);
        Assert.Empty(page.Items);
        Assert.False(page.HasEditor);

        await main.Collection.CreateCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Format("Storage_AlreadyExists", _platform.PathToPick), main.Collection.Message);

        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "Oric";
        _platform.PathToPick = first;
        await main.Collection.OpenCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Storage_UnsavedChanges"), main.Collection.Message);
        await page.CancelCommand.ExecuteAsync(null);
        await main.Collection.OpenCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Storage_Opened"), main.Collection.Message);
        Assert.Single(page.Items);

        _platform.PathToPick = Path.Combine(_folder, "photos");
        await main.Collection.MoveFilesCommand.ExecuteAsync(null);
        Assert.Equal(_platform.PathToPick, main.Collection.Paths.Files);
        main.SelectedTab = 6;
        main.SelectedSettings = 3;
        window.UpdateLayout();
        Screenshot.Save(window, "emplacements.png");
    }

    [AvaloniaFact]
    public async Task The_server_page_shows_accounts_and_addresses()
    {
        var (window, _) = await OpenAsync();
        var main = _services.GetRequiredService<MainViewModel>();
        main.SelectedTab = 6;
        main.SelectedSettings = 5;
        main.Server.NewName = "Visiteur";
        main.Server.NewRole = main.Server.Roles[1];
        await main.Server.AddAccountCommand.ExecuteAsync(null);
        main.Server.NewName = "Zem";
        main.Server.NewRole = main.Server.Roles[0];
        await main.Server.AddAccountCommand.ExecuteAsync(null);
        await main.Server.StartCommand.ExecuteAsync(null);
        main.Server.Selected = main.Server.Accounts.Single(account => account.Name == "Visiteur");
        window.UpdateLayout();

        var link = window.GetVisualDescendants().OfType<HyperlinkButton>().Single(button => button.CommandParameter is Uri);
        link.Command!.Execute(link.CommandParameter);
        Assert.Equal(main.Server.Addresses, _platform.OpenedPages);
        Assert.Equal(2, window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "AccountList").ItemCount);
        Screenshot.Save(window, "serveur.png");

        main.Server.RoleEditor.Selected = main.Server.RoleEditor.Roles[1];
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<Avalonia.Controls.StackPanel>().Single(panel => panel.Name == "RolesPanel").BringIntoView();
        window.UpdateLayout();
        Screenshot.Save(window, "roles.png");
    }

    [AvaloniaFact]
    public async Task Backups_are_set_in_the_configuration_page_and_a_failure_is_announced()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        var main = _services.GetRequiredService<MainViewModel>();
        var settings = _services.GetRequiredService<AppSettings>();
        Assert.True(main.Backup.IsEnabled);

        main.Backup.Frequency = BackupViewModel.Frequencies.Single(choice => choice.Value == BackupFrequency.Weekly);
        main.Backup.Count = 3;
        main.Backup.Count = null;
        Assert.Equal((BackupFrequency.Weekly, 3), (settings.BackupFrequency, settings.BackupCount));

        // Un fichier à la place du dossier fait échouer la sauvegarde.
        var folder = Path.Combine(_folder, "copies");
        _platform.PathToPick = folder;
        await main.Backup.ChangeFolderCommand.ExecuteAsync(null);
        Assert.Equal(folder, main.Backup.Folder);
        Directory.Delete(folder);
        await File.WriteAllTextAsync(folder, string.Empty);
        await main.Backup.RunCommand.ExecuteAsync(null);
        Assert.True(main.Backup.HasFailed);

        File.Delete(folder);
        await main.Backup.RunCommand.ExecuteAsync(null);
        Assert.False(main.Backup.HasFailed);
        Assert.Equal(Texts.Get("Backup_Done"), main.Backup.Message);
        Assert.Single(Directory.GetFiles(folder));

        main.Backup.Count = 5;
        main.ShowBackupSettingsCommand.Execute(null);
        window.UpdateLayout();
        Screenshot.Save(window, "sauvegarde.png");
        Assert.True(window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "BackupNowButton").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task A_missing_database_is_not_replaced_by_an_empty_one()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");

        // Le logiciel se ferme, puis la base disparaît avant le lancement suivant.
        window.Close();
        await _services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        _services = CreateServices();
        var path = Path.Combine(_folder, "collection.db");
        var moved = Path.Combine(_folder, "deplacee.db");
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            if (File.Exists(path + suffix))
            {
                File.Move(path + suffix, moved + suffix);
            }
        }

        var main = _services.GetRequiredService<MainViewModel>();
        await main.InitializeAsync();
        Assert.False(main.IsReady);
        Assert.Equal(Texts.Format("Storage_Missing", path), main.StartupError);
        Assert.False(File.Exists(path));

        _platform.PathToPick = moved;
        await main.Collection.OpenCommand.ExecuteAsync(null);
        Assert.Null(main.StartupError);
        Assert.True(main.IsReady);
        Assert.Single(main.Machines.Items);
    }

    [AvaloniaFact]
    public void Every_table_column_has_its_own_title()
    {
        foreach (var (kind, language) in Enum.GetValues<HardwareKind>().SelectMany(kind => AppLanguage.All.Select(language => (kind, language))))
        {
            var titles = AppLanguage.In(language, () => TableColumns.For(kind).Select(column => TableLabels.ColumnLabel(column, kind)).ToList());
            Assert.Equal(titles.Distinct(StringComparer.OrdinalIgnoreCase), titles);
        }
    }

    [AvaloniaFact]
    public async Task A_table_written_in_another_language_can_be_imported()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        _platform.ArchiveToPick = new("machines.csv", () => Task.FromResult<Stream>(
            new MemoryStream("Name;Manufacturer;Working state;Original box\nZX81;Sinclair;Not working;Yes\n"u8.ToArray())));
        await main.Tables.ChooseFileCommand.ExecuteAsync(null);
        await main.Tables.ConfirmImportCommand.ExecuteAsync(null);
        Assert.Equal("Sinclair ZX81", Assert.Single(page.Items).Title);

        _platform.ArchiveToPick = new("machines.csv", () => Task.FromResult<Stream>(new MemoryStream("Titel\nZX81\n"u8.ToArray())));
        await main.Tables.ChooseFileCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Table_NoNameColumn"), main.Tables.ImportMessage);
    }

    [AvaloniaFact]
    public async Task The_chosen_language_is_kept_for_the_next_start()
    {
        var (window, _) = await OpenAsync();
        var settings = ((MainViewModel)window.DataContext!).Settings;
        settings.Language = SettingsViewModel.Languages.Single(language => language.Value == AppLanguage.English);
        Assert.StartsWith("Quit and reopen", settings.LanguageMessage, StringComparison.Ordinal);

        var kept = ((MainViewModel)(await OpenAsync()).Window.DataContext!).Settings;
        Assert.Equal(AppLanguage.English, kept.Language.Value);
        kept.Language = SettingsViewModel.Languages.Single(language => language.Value == AppLanguage.French);
        Assert.Null(kept.LanguageMessage);
    }

    [AvaloniaFact]
    public async Task The_date_format_changes_at_once_and_never_the_dates()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await page.CreateCommand.ExecuteAsync(null);
        var editor = page.Editor!;
        editor.Name = "Datée";
        editor.EnteredOn = new DateTime(2019, 5, 6);
        string? Shown() => window.GetVisualDescendants().OfType<CalendarDatePicker>().Single(picker => picker.Name == "EnteredPicker")
            .GetVisualDescendants().OfType<TextBox>().First().Text;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("06.05.2019", Shown());
        var records = main.SelectedTab;
        try
        {
            foreach (var (format, expected) in new[] { ("MM/dd/yyyy", "05/06/2019"), ("yyyy-MM-dd", "2019-05-06"), ("dd/MM/yyyy", "06/05/2019"), (null, "06.05.2019") })
            {
                main.SelectedTab = 6;
                Dispatcher.UIThread.RunJobs();
                main.Settings.DateFormat = SettingsViewModel.DateFormatChoices.Single(choice => choice.Value == format);
                main.SelectedTab = records;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((expected, new DateTime(2019, 5, 6)), (Shown(), page.Editor!.EnteredOn));
            }
        }
        finally
        {
            DateFormats.Use(null);
        }
    }

    [AvaloniaFact]
    public async Task An_encrypted_export_can_be_imported_after_confirmation()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        main.Export.UsesPassword = true;
        main.Export.Password = "court";
        await main.Export.ExportCommand.ExecuteAsync(null);
        Assert.Null(_platform.CreatedFile);
        main.Export.Password = "une phrase assez longue";
        await main.Export.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Export_PasswordMismatch"), main.Export.Message);
        main.Export.RepeatedPassword = main.Export.Password;
        await main.Export.ExportCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Export_Done"), main.Export.Message);

        var content = _platform.CreatedFile!.ToArray();
        _platform.ArchiveToPick = new("export.rdi", () => Task.FromResult<Stream>(new MemoryStream(content)));
        await AddAsync(page, editor => editor.Name = "Atari 520 ST");

        await main.Import.ChooseCommand.ExecuteAsync(null);
        Assert.True(main.Import.NeedsPassword);
        main.Import.Password = "un autre mot de passe";
        await main.Import.VerifyCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Import_WrongPassword"), main.Import.Message);
        main.Import.Password = "une phrase assez longue";
        await main.Import.VerifyCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Format("Import_Confirm", 1, 0, 0, 0), main.Import.Question);
        Assert.Equal(2, page.Items.Count);
        main.Dispose();
        await main.Import.ReplaceCommand.ExecuteAsync(null);
        Assert.Equal(2, page.Items.Count);
        await main.Import.ChooseCommand.ExecuteAsync(null);
        main.Import.Password = "une phrase assez longue";
        await main.Import.VerifyCommand.ExecuteAsync(null);
        main.SelectedTab = 5;
        OpenDatabasePage(window);
        window.UpdateLayout();
        Screenshot.Save(window, "import.png");

        await main.Import.ReplaceCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Import_Done"), main.Import.Message);
        Assert.Equal("Amiga 500", Assert.Single(page.Items).Title);
        Assert.False(page.HasEditor);
    }

    [AvaloniaFact]
    public async Task An_invalid_record_explains_the_problem_and_stays_open()
    {
        var (_, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Notes = "Sans nom";

        await page.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Get("Problem_NameRequired"), page.Message);
        Assert.Equal("Sans nom", page.Editor.Notes);
        Assert.True(page.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task Photos_are_saved_shown_and_opened()
    {
        var (window, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "ZX Spectrum";
        _platform.FilesToPick = [Photo("face.png")];
        await page.AddPhotosCommand.ExecuteAsync(null);

        // La vignette s'agrandit même avant l'enregistrement.
        window.UpdateLayout();
        var thumbnail = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("thumbnail"));
        Assert.True(thumbnail.IsEffectivelyEnabled);
        thumbnail.BringIntoView();
        window.UpdateLayout();
        Screenshot.Save(window, "fiche-vignette.png");
        thumbnail.Command!.Execute(thumbnail.CommandParameter);
        await WaitUntilAsync(() => page.LargePhoto is not null);
        Assert.Equal("face.png", page.LargePhotoTitle);
        page.CloseLargePhotoCommand.Execute(null);
        await page.SaveCommand.ExecuteAsync(null);

        var photo = Assert.Single(page.Editor.Photos);
        Assert.True(photo.IsMain);
        Assert.NotNull(photo.Thumbnail);
        await page.EnlargePhotoCommand.ExecuteAsync(photo);
        Assert.NotNull(page.LargePhoto);
        page.CloseLargePhotoCommand.Execute(null);
        await page.OpenAttachmentCommand.ExecuteAsync(photo);
        Assert.True(File.Exists(Assert.Single(_platform.OpenedFiles)));

        // Une photo disparue du disque le dit, sans fermer l'application.
        File.Delete(_platform.OpenedFiles[0]);
        await page.EnlargePhotoCommand.ExecuteAsync(photo);
        Assert.Null(page.LargePhoto);
        Assert.Equal(Texts.Get("Photo_Unreadable"), page.Message);
    }

    [AvaloniaFact]
    public async Task A_disguised_file_is_refused()
    {
        var (_, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "ZX Spectrum";
        _platform.FilesToPick = [new("piege.png", () => Task.FromResult<Stream>(new MemoryStream("MZ programme"u8.ToArray())))];
        await page.AddPhotosCommand.ExecuteAsync(null);

        await page.SaveCommand.ExecuteAsync(null);

        Assert.Equal(Texts.Format("File_ContentMismatch", "piege.png"), page.Message);
        Assert.Empty(page.Items);
    }

    [AvaloniaFact]
    public async Task Search_ignores_accents_and_deletion_is_confirmed()
    {
        var (_, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Thomson MO5 édition école");
        await AddAsync(page, editor => editor.Name = "Atari 520 ST");

        page.SearchText = "ecole";
        await WaitUntilAsync(() => page.Items.Count == 1);
        page.Selected = page.Items[0];
        await WaitUntilAsync(() => page.Editor?.Id == page.Items[0].Id);
        page.AskDeleteCommand.Execute(null);
        Assert.Single(page.Items);
        await page.ConfirmCommand.ExecuteAsync(null);

        Assert.Empty(page.Items);
        page.SearchText = null;
        await WaitUntilAsync(() => page.Items.Count == 1);
        Assert.Equal("Atari 520 ST", page.Items[0].Title);
    }

    [AvaloniaFact]
    public async Task Price_search_opens_the_chosen_country()
    {
        var (_, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        var editor = page.Editor!;
        editor.Manufacturer = "Commodore";
        editor.Name = "Amiga 500 & écran";

        Assert.Equal("CH", editor.SearchCountry.Value);
        await page.SearchPricesCommand.ExecuteAsync(editor.SearchSites[0]);
        editor.SearchCountry = HardwareEditorViewModel.Countries.Single(country => country.Value == "FR");
        await page.SearchPricesCommand.ExecuteAsync(editor.SearchSites[0]);

        Assert.Equal("https://www.ricardo.ch/fr/s/Commodore%20Amiga%20500%20%26%20%C3%A9cran", _platform.OpenedPages[0].AbsoluteUri);
        Assert.Equal("www.ebay.fr", _platform.OpenedPages[1].Host);
        Assert.EndsWith("_nkw=Commodore%20Amiga%20500%20%26%20%C3%A9cran", _platform.OpenedPages[1].AbsoluteUri, StringComparison.Ordinal);
        Assert.All(Markets.All.SelectMany(market => market.Sites), site => Assert.Equal("https", site.UrlFor("a").Scheme));
    }

    [AvaloniaTheory]
    [InlineData("12.50")]
    [InlineData("12,50")]
    public async Task A_typed_price_accepts_a_point_or_a_comma(string typed)
    {
        var (window, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        window.UpdateLayout();

        window.GetVisualDescendants().OfType<NumericUpDown>().Single(box => box.Name == "PurchasePriceBox")
            .GetVisualDescendants().OfType<TextBox>().Single().Focus();
        window.KeyTextInput(typed);
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);

        Assert.Equal(12.50m, page.Editor!.PurchasePrice);
    }

    [AvaloniaFact]
    public void Every_market_has_a_displayed_country()
    {
        Assert.Equal(Markets.All.Select(market => market.Country), HardwareEditorViewModel.Countries.Select(country => country.Value));
    }

    [AvaloniaFact]
    public async Task Closing_with_unsaved_changes_asks_first()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "Amiga";

        window.Close();
        Assert.True(window.IsVisible);
        Assert.True(main.IsAskingToClose);

        main.ConfirmCloseCommand.Execute(null);
        Assert.False(window.IsVisible);
    }

    [AvaloniaFact]
    public async Task Complete_record_is_displayed()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Atari 520 ST");
        await page.CreateCommand.ExecuteAsync(null);
        var editor = page.Editor!;
        editor.Name = "Amiga 500";
        editor.Manufacturer = "Commodore";
        editor.Family = "Commodore";
        editor.Category = "Micro-ordinateur";
        editor.Year = 1987;
        editor.Processor = "Motorola 68000";
        editor.Memory = "512 Ko";
        editor.Working = HardwareEditorViewModel.WorkingStates[1];
        editor.Rarity = HardwareEditorViewModel.Rarities.Single(choice => choice.Label == "Très rare");
        editor.Condition = editor.Conditions[3];
        editor.HasOriginalBox = true;
        editor.BoxCondition = editor.Conditions[5];
        editor.HasOriginalManual = true;
        editor.ManualCondition = editor.Conditions[4];
        editor.AddAccessoryCommand.Execute(null);
        editor.Accessories[0].Name = "Souris";
        editor.AddAccessoryCommand.Execute(null);
        editor.Accessories[1].Name = "Câble vidéo";
        editor.Accessories[1].Function = "Image et son";
        editor.Accessories[1].Characteristics = "DB23 vers péritel, 2 m";
        editor.Accessories[1].UsedWith = "Moniteur 1084";
        editor.KeyboardLayout = "QWERTZ";
        editor.GraphicsCard = "Picasso II";
        editor.OperatingSystem = "AmigaOS";
        editor.AddStorageCommand.Execute(null);
        (editor.Storages[0].Type, editor.Storages[0].Interface, editor.Storages[0].Capacity) = ("Disque dur", "IDE", "120 Go");
        editor.AddStorageCommand.Execute(null);
        (editor.Storages[1].Type, editor.Storages[1].Interface, editor.Storages[1].Capacity) = ("Disque dur", "SCSI", "50 Go");
        editor.Battery = "LR6 (AA)";
        editor.BatteryCount = 4;
        editor.HasSupply = true;
        editor.SupplyVoltage = "9 V alternatif (CA)";
        editor.SupplyConnector = "DIN 7 broches";
        editor.SupplyReference = "PSU 251053-01";
        editor.PurchasePrice = 120;
        editor.AddEstimateCommand.Execute(null);
        editor.Estimates[0].Low = 150;
        editor.Estimates[0].High = 220;
        _platform.FilesToPick = [Photo("face.png"), Photo("dos.png")];
        await page.AddPhotosCommand.ExecuteAsync(null);
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Hardware_Saved"), page.Message);

        window.UpdateLayout();
        Screenshot.Save(window, "machine-haut.png");
        var scroll = window.GetVisualDescendants().OfType<HardwareEditorView>().First()
            .GetVisualDescendants().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, 680);
        window.UpdateLayout();
        Screenshot.Save(window, "machine-milieu.png");
        scroll.ScrollToEnd();
        window.UpdateLayout();
        Screenshot.Save(window, "machine-bas.png");
        Assert.False(page.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task User_gives_a_search_key_and_sees_the_pages_read()
    {
        var (window, page) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        var settings = _services.GetRequiredService<AppSettings>();
        var search = main.Settings.WebSearch;
        (main.SelectedTab, main.SelectedSettings, search.Input) = (6, 1, "tvly-essai");
        Assert.False(search.SaveCommand.CanExecute(null));
        search.HasAccepted = true;
        Assert.True(search.SaveCommand.CanExecute(null));
        await search.SaveCommand.ExecuteAsync(null);
        Assert.Equal((Texts.Get("WebSearch_InternetClosed"), null), (search.Message, settings.WebSearchKey));
        Assert.Empty(_search.Received);

        settings.AllowsInternet = true;
        _search.Problem = LookupProblem.RefusedKey;
        await search.SaveCommand.ExecuteAsync(null);
        Assert.Equal((Texts.Get("WebSearch_RefusedKey"), null, "tvly-essai"), (search.Message, settings.WebSearchKey, search.Input));

        _search.Problem = null;
        await search.SaveCommand.ExecuteAsync(null);
        Assert.Equal(("tvly-essai", null, true), (settings.WebSearchKey, search.Input, search.HasKey));
        Assert.False(search.HasAccepted);
        Assert.Contains("12", search.Message, StringComparison.Ordinal);
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "SearchKeyBox").FindAncestorOfType<ScrollViewer>()!.Offset = new Vector(0, 420);
        window.UpdateLayout();
        Screenshot.Save(window, "recherche-internet.png");

        main.SelectedTab = 1;
        await AddAsync(page, editor => editor.Name = "Atari 520 ST");
        settings.AiModel = "qwen";
        _search.Pages.Add(new FoundPage("Atari ST", new Uri("https://www.atari-forum.com/st"), "Le 520 ST a 512 Ko."));
        _search.Pages.Add(new FoundPage("ST", new Uri("https://www.old-computers.com/st"), "512 Ko de mémoire."));
        _chat.Fields.SetResult(new Dictionary<string, string> { ["chercher"] = "oui", ["question_en_anglais"] = "How much memory in the Atari 520 ST?" });
        await page.Chat.OpenCommand.ExecuteAsync(null);
        page.Chat.Input = "Combien de mémoire ?";
        await page.Chat.SendCommand.ExecuteAsync(null);
        Assert.Equal(["www.atari-forum.com", "www.old-computers.com"], page.Chat.Messages[^1].Sources.Select(source => source.Host));
        Assert.Contains("How much memory in the Atari 520 ST?", page.Chat.Message, StringComparison.Ordinal);
        window.UpdateLayout();
        Screenshot.Save(window, "chat-internet.png");

        _search.Problem = LookupProblem.NoCredit;
        page.Chat.Input = "Et le son ?";
        await page.Chat.SendCommand.ExecuteAsync(null);
        Assert.Equal((4, Texts.Get("WebSearch_NoCredit")), (page.Chat.Messages.Count, page.Chat.Message));

        search.RemoveCommand.Execute(null);
        page.Chat.Refresh();
        Assert.Equal((null, false), (settings.WebSearchKey, page.Chat.CanSearchWeb));
    }

    [AvaloniaFact]
    public async Task User_changes_a_prompt_and_restores_the_original()
    {
        var (window, _) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        var settings = _services.GetRequiredService<AppSettings>();
        (main.SelectedTab, main.SelectedSettings) = (6, 1);
        var prompts = main.Settings.Prompts;
        prompts.Prompt = PromptsViewModel.Prompts.Single(choice => choice.Value == AiPrompt.Fill);
        Assert.False(prompts.SaveCommand.CanExecute(null));
        Assert.False(prompts.RestoreCommand.CanExecute(null));

        prompts.Text = "Remplis en {langue}.";
        prompts.SaveCommand.Execute(null);
        Assert.Equal(("Remplis en {langue}.", Texts.Get("Prompts_Changed")), (settings.PromptOf(AiPrompt.Fill), prompts.Status));
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "RestorePrompt")
            .FindAncestorOfType<ScrollViewer>()!.ScrollToEnd();
        window.UpdateLayout();
        Screenshot.Save(window, "prompts.png");

        // Le navigateur a changé le texte pendant ce temps, mais une saisie en cours reste.
        settings.ChangePrompt(AiPrompt.Fill, "Autre");
        main.Settings.Refresh();
        Assert.Equal("Autre", prompts.Text);
        prompts.Text = "En cours";
        settings.ChangePrompt(AiPrompt.Fill, "Encore autre");
        main.Settings.Refresh();
        Assert.Equal("En cours", prompts.Text);

        prompts.RestoreCommand.Execute(null);
        Assert.Equal((AiPrompts.DefaultOf(AiPrompt.Fill), Texts.Get("Prompts_Original")), (prompts.Text, prompts.Status));
        Assert.False(settings.HasOwnPrompt(AiPrompt.Fill));
    }

    [AvaloniaFact]
    public async Task User_downloads_a_model_for_the_embedded_ai()
    {
        var (window, _) = await OpenAsync();
        var main = (MainViewModel)window.DataContext!;
        var settings = _services.GetRequiredService<AppSettings>();
        (main.SelectedTab, main.SelectedSettings) = (6, 1);
        window.UpdateLayout();
        var models = main.Settings.Embedded;
        Assert.True(main.Settings.IsEmbedded);
        Assert.Null(settings.Ai);
        Screenshot.Save(window, "ia-integree.png");

        await models.DownloadCommand.ExecuteAsync(models.Rows[0]);
        Assert.Equal(Texts.Get("Models_InternetClosed"), models.Message);

        settings.AllowsInternet = true;
        _models.Failure = new ModelException(ModelProblem.NotEnoughSpace);
        await models.DownloadCommand.ExecuteAsync(models.Rows[0]);
        Assert.Equal(Texts.Get("Models_NotEnoughSpace"), models.Message);
        _models.Failure = null;
        await models.DownloadCommand.ExecuteAsync(models.Rows[0]);
        Assert.Equal((true, false), (models.Rows[0].IsInstalled, models.Rows[1].IsInstalled));
        Assert.Equal(new AiServer(AppSettings.EmbeddedAddress, models.Rows[0].Model.FileName), settings.Ai);

        // La carte utilisée paraît au retour sur la page.
        Assert.Equal(Texts.Get("Models_NoPlacement"), models.Placement);
        var library = _services.GetRequiredService<ModelLibrary>();
        foreach (var (card, layers, expected) in new[]
        {
            (null, 0, "essai.gguf, calculé par le processeur seul."), ("RTX 3060", 43, "essai.gguf, entièrement sur RTX 3060."),
            ("RTX 3060", 18, "essai.gguf, 18 couches sur 43 avec RTX 3060."),
        })
        {
            main.SelectedTab = 1;
            library.LastPlacement = new ModelPlacement("essai.gguf", card, layers, 43);
            (main.SelectedTab, main.SelectedSettings) = (6, 1);
            window.UpdateLayout();
            Assert.Contains(expected, window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PlacementText").Text, StringComparison.Ordinal);
        }

        Screenshot.Save(window, "ia-carte.png");

        // Un dossier vide n'a plus de modèle à utiliser.
        _models.Names.Clear();
        _platform.PathToPick = Path.GetTempPath();
        await models.ChooseFolderCommand.ExecuteAsync(null);
        Assert.Equal(Path.GetTempPath(), settings.ModelFolder);
        Assert.Null(settings.Ai);
    }

    [AvaloniaFact]
    public async Task User_writes_a_query_with_suggestions()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => (editor.Name, editor.Family, editor.Manufacturer) = ("HB-75", "MSX", "Sony"));
        await AddAsync(page, editor =>
        {
            (editor.Name, editor.Family, editor.Manufacturer) = ("VG-8235", "MSX", "Philips");
            editor.AddEstimateCommand.Execute(null);
            editor.Estimates[0].Low = 150;
        });
        await AddAsync(page, editor => (editor.Name, editor.Family, editor.Manufacturer) = ("Amiga 500", "Commodore", "Commodore"));
        window.UpdateLayout();
        var view = window.GetVisualDescendants().OfType<HardwareSearchView>().Single(shown => shown.IsEffectivelyVisible);
        var box = view.GetVisualDescendants().OfType<TextBox>().Single(field => field.Name == "SearchBox");
        var popup = view.FindControl<Avalonia.Controls.Primitives.Popup>("SuggestionPopup")!;
        var list = view.FindControl<ListBox>("SuggestionList")!;
        IEnumerable<string> Shown() => list.ItemsSource!.Cast<SuggestionRow>().Select(row => row.Text);
        box.Focus();

        window.KeyTextInput("? mac");
        await WaitUntilAsync(() => popup.IsOpen && list.ItemCount == 1);
        Assert.Contains("« mac »", page.QueryMessage, StringComparison.Ordinal);
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Assert.Equal("? machine", box.Text);
        window.KeyTextInput(":");
        await WaitUntilAsync(() => popup.IsOpen && Shown().SequenceEqual(["Commodore", "MSX"]));
        Screenshot.Save(window, "requete-propositions.png");
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal("? machine:MSX", box.Text);
        await WaitUntilAsync(() => page.Items.Count == 2 && page.QueryMessage is null);

        // Une requête incomplète garde la liste, et Entrée n'interroge pas l'IA.
        window.KeyTextInput(" and NOT");
        await WaitUntilAsync(() => page.QueryMessage is not null);
        Assert.Equal(2, page.Items.Count);
        window.KeyTextInput(" Prixestimé");
        await WaitUntilAsync(() => page.Items.Count == 1);
        Assert.Equal("Sony HB-75", page.Items[0].Title);
        Assert.False(page.SmartSearchCommand.CanExecute(null));
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.False(page.SmartSearch.NeedsModel);
        window.UpdateLayout();
        Screenshot.Save(window, "requete.png");

        page.ShowsTable = true;
        page.SearchText = "? tri:fabricant-";
        await WaitUntilAsync(() => page.Table.Rows.Count == 3);
        Assert.Equal(["HB-75", "VG-8235", "Amiga 500"], page.Table.Rows.Select(row => row.Cells[TableColumn.Name]));

        var help = view.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "QueryHelpButton");
        help.Flyout!.ShowAt(help);
        window.UpdateLayout();
        Screenshot.Save(window, "requete-aide.png");
        help.Flyout.Hide();
        page.TryQueryCommand.Execute(page.QueryExamples[0]);
        await WaitUntilAsync(() => page.Table.Rows.Count == 1 && page.QueryMessage is null);

        page.SearchText = "amiga";
        await WaitUntilAsync(() => page.Table.Rows.Count == 1 && page.SmartSearchCommand.CanExecute(null));
    }

    [AvaloniaFact]
    public async Task User_keeps_a_query_and_finds_it_again()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => (editor.Name, editor.Family) = ("HB-75", "MSX"));
        await AddAsync(page, editor => (editor.Name, editor.Family) = ("Amiga 500", "Commodore"));
        window.UpdateLayout();
        var view = window.GetVisualDescendants().OfType<HardwareSearchView>().Single(shown => shown.IsEffectivelyVisible);
        var star = view.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "SavedQueriesButton");
        star.Flyout!.ShowAt(star);
        Assert.True(page.HasNoSavedQuery);

        page.QueryName = "Mes MSX";
        Assert.False(page.SaveQueryCommand.CanExecute(null));
        page.SearchText = "? machin";
        await page.SaveQueryCommand.ExecuteAsync(null);
        Assert.Contains("« machin »", page.SavedQueryMessage, StringComparison.Ordinal);
        page.SearchText = "? machine:MSX and not estimate";
        await page.SaveQueryCommand.ExecuteAsync(null);
        Assert.Equal(("La requête « Mes MSX » est enregistrée.", null), (page.SavedQueryMessage, page.QueryName));

        // Une requête d'une autre partie de la collection reste visible, avec la raison de son refus.
        await _services.GetRequiredService<ISavedQueries>().SaveAsync(
            "Livres incomplets", CollectionQuery.Read("? format:papier et pas complet", HardwareKind.Work, QueryLabels.Words), TestContext.Current.CancellationToken);
        star.Flyout.Hide();
        star.Flyout.ShowAt(star);
        await WaitUntilAsync(() => page.SavedQueries.Count == 2);
        Assert.Equal([false, true], page.SavedQueries.Select(line => line.IsUsable));
        Assert.Contains("« format »", page.SavedQueries[0].Tip, StringComparison.Ordinal);
        window.UpdateLayout();
        Screenshot.Save(window, "requetes-favorites.png");

        page.SearchText = null;
        await WaitUntilAsync(() => page.Items.Count == 2);
        page.TryQueryCommand.Execute(page.SavedQueries[1].Text);
        Assert.Equal("? machine:MSX et pas prixestimé", page.SearchText);
        await WaitUntilAsync(() => page.Items.Count == 1);
        await page.DeleteQueryCommand.ExecuteAsync(page.SavedQueries[1]);
        Assert.Equal("Livres incomplets", Assert.Single(page.SavedQueries).Name);
    }

    [AvaloniaFact]
    public async Task User_searches_with_a_sentence_and_removes_a_filter()
    {
        var (window, page) = await OpenAsync();
        await AddAsync(page, editor => (editor.Name, editor.Family, editor.Year) = ("Amiga 500", "Commodore", 1987));
        await AddAsync(page, editor => (editor.Name, editor.Family, editor.Year) = ("Amiga 1200", "Commodore", 1992));
        await AddAsync(page, editor => (editor.Name, editor.Family, editor.Year) = ("Atari 520 ST", "Atari", 1985));
        var search = page.SmartSearch;

        page.SearchText = "mes Commodore d’avant 1990 sans boîte";
        await search.SearchCommand.ExecuteAsync(page.SearchText);
        Assert.True(search.NeedsModel);

        _services.GetRequiredService<AppSettings>().AiModel = "qwen";
        _chat.Fields.SetResult(new Dictionary<string, string> { ["boite"] = "non" });
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "SearchBox" && box.IsEffectivelyVisible).Focus();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitUntilAsync(() => search.HasFilter && page.Items.Count == 1);
        Assert.Equal("Amiga 500", Assert.Single(page.Items).Title);
        Assert.Equal(["Machine : Commodore", "Jusqu’à 1989", "Sans boîte d’origine"], search.Chips.Select(chip => chip.Label));
        Screenshot.Save(window, "recherche-ia.png");

        search.RemoveCommand.Execute(search.Chips[1]);
        await WaitUntilAsync(() => page.Items.Count == 2);
        page.ShowsTable = true;
        await WaitUntilAsync(() => page.Table.Rows.Count == 2);
        page.ShowsTable = false;

        // Écrire d'autres mots revient à la recherche par mots.
        page.SearchText = "520 ST";
        await WaitUntilAsync(() => page.Items.Count == 1);
        Assert.False(search.HasFilter);
        Assert.Equal("Atari 520 ST", Assert.Single(page.Items).Title);

        // Aucun mot ne suffit ici : l'IA est interrogée.
        const string Question = "ce qui est encore en panne";
        _chat.Fields = new();
        var failed = search.SearchCommand.ExecuteAsync(Question);
        Assert.True(search.IsBusy);
        _chat.Fields.SetException(new LookupException(LookupProblem.Unreachable));
        await failed;
        Assert.StartsWith(Texts.Get("Ai_Unreachable"), search.Message, StringComparison.Ordinal);
        Assert.Single(page.Items);

        _chat.Fields = new();
        _chat.Fields.SetResult(new Dictionary<string, string>());
        await search.SearchCommand.ExecuteAsync(Question);
        Assert.Equal((Texts.Get("Search_NotUnderstood"), false), (search.Message, search.HasFilter));

        _chat.Fields = new();
        var stopped = search.SearchCommand.ExecuteAsync(Question);
        search.CloseCommand.Execute(null);
        await stopped;
        Assert.Equal((false, null), (search.IsBusy, search.Message));
    }

    [AvaloniaFact]
    public async Task A_change_made_in_the_browser_appears_without_changing_page()
    {
        var (_, page) = await OpenAsync();
        await AddAsync(page, editor => editor.Name = "Amiga 500");
        var main = _services.GetRequiredService<MainViewModel>();
        await main.FollowChangesAsync();
        var shown = page.Editor;
        await main.FollowChangesAsync();
        Assert.Same(shown, page.Editor);

        // Le serveur web enregistre avec le même service.
        var service = _services.GetRequiredService<IHardwareService>();
        async Task ChangeAsync(string notes) => Assert.NotNull((await service.SaveAsync(
            (await service.GetAsync(shown!.Id!.Value))! with { Notes = notes, Name = "Amiga " + notes }, createMissingEntries: false)).Id);
        await ChangeAsync("600");
        await WaitUntilAsync(() => page.Items.Any(item => item.Title == "Amiga 600"));
        await WaitUntilAsync(() => page.Editor?.Notes == "600");
        Assert.Equal((Texts.Get("Hardware_ChangedElsewhere"), "Amiga 600"), (page.Message, page.Selected?.Title));

        // Une saisie en cours reste, et l'enregistrement refuse d'écraser l'autre version.
        page.Editor!.Notes = "ma saisie";
        await ChangeAsync("1200");
        await WaitUntilAsync(() => page.Items.Any(item => item.Title == "Amiga 1200"));
        Assert.Equal("ma saisie", page.Editor!.Notes);
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Hardware_Outdated"), page.Message);

        await page.CancelCommand.ExecuteAsync(null);
        await service.DeleteAsync(shown!.Id!.Value);
        await WaitUntilAsync(() => page.Editor is null);
        Assert.Empty(page.Items);
        Assert.Equal(Texts.Get("Hardware_Missing"), page.Message);
    }

    private async Task<(MainWindow Window, HardwarePageViewModel Page)> OpenAsync()
    {
        var main = _services.GetRequiredService<MainViewModel>();
        var window = new MainWindow { DataContext = main };
        window.Show();
        await main.InitializeAsync();
        main.SelectedTab = 1;
        window.UpdateLayout();
        Assert.True(main.IsReady);
        return (window, main.Machines);
    }

    private static async Task AddAsync(HardwarePageViewModel page, Action<HardwareEditorViewModel> fill)
    {
        await page.CreateCommand.ExecuteAsync(null);
        fill(page.Editor!);
        await page.SaveCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Hardware_Saved"), page.Message);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    private static AttachmentSource Photo(string name) => new(name, () =>
    {
        using var bitmap = new WriteableBitmap(new PixelSize(64, 48), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        var content = new MemoryStream();
        bitmap.Save(content, PngBitmapEncoderOptions.Default);
        content.Position = 0;
        return Task.FromResult<Stream>(content);
    });

    private static AttachmentSource Csv(string text) =>
        new("import.csv", () => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(text))));

    private static void OpenDatabasePage(MainWindow window)
    {
        window.UpdateLayout();
        window.GetVisualDescendants().OfType<TabControl>().Single(tabs => tabs.Name == "ExchangePages").SelectedIndex = 2;
        window.UpdateLayout();
    }
}
