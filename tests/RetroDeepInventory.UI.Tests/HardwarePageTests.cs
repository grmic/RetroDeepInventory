using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Pricing;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Files;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Platform;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI.Tests;

/// <summary>Écran des fiches avec la vraie base et les vrais fichiers, dans un dossier temporaire.</summary>
public sealed class HardwarePageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("retrodeep-ui-").FullName;
    private readonly FakePlatform _platform = new();
    private readonly ServiceProvider _services;

    public HardwarePageTests() => _services = new ServiceCollection()
        .AddLogging()
        .AddApplicationModule()
        .AddSqliteDataModule(Path.Combine(_folder, "collection.db"))
        .AddFilesModule(Path.Combine(_folder, "fichiers"))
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
        var (_, page) = await OpenAsync();
        await page.CreateCommand.ExecuteAsync(null);
        page.Editor!.Name = "ZX Spectrum";
        _platform.FilesToPick = [Photo("face.png")];
        await page.AddPhotosCommand.ExecuteAsync(null);
        await page.SaveCommand.ExecuteAsync(null);

        var photo = Assert.Single(page.Editor.Photos);
        Assert.True(photo.IsMain);
        Assert.NotNull(photo.Thumbnail);
        await page.OpenAttachmentCommand.ExecuteAsync(photo);
        Assert.True(File.Exists(Assert.Single(_platform.OpenedFiles)));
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
        editor.Condition = editor.Conditions[3];
        editor.HasOriginalBox = true;
        editor.BoxCondition = editor.Conditions[5];
        editor.AddAccessoryCommand.Execute(null);
        editor.Accessories[0].Name = "Souris";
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
        scroll.Offset = new Vector(0, 620);
        window.UpdateLayout();
        Screenshot.Save(window, "machine-milieu.png");
        scroll.ScrollToEnd();
        window.UpdateLayout();
        Screenshot.Save(window, "machine-bas.png");
        Assert.False(page.HasUnsavedChanges);
    }

    private async Task<(MainWindow Window, HardwarePageViewModel Page)> OpenAsync()
    {
        var main = _services.GetRequiredService<MainViewModel>();
        var window = new MainWindow { DataContext = main };
        window.Show();
        await main.InitializeAsync();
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
}
