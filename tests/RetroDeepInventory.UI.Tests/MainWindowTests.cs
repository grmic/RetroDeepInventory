using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.ReferenceLists;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI.Tests;

public class MainWindowTests
{
    private readonly FakeList<Family> _families = new([.. StarterLists.Families]);
    private readonly FakeList<Category> _categories = new([.. StarterLists.Categories]);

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
        SaveScreenshot(window);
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

    private async Task<(MainWindow Window, MainViewModel Main)> OpenAsync(FakeStorage? storage = null)
    {
        var main = new MainViewModel(storage ?? new FakeStorage(), _families, _categories, NullLogger<MainViewModel>.Instance);
        var window = new MainWindow { DataContext = main };
        window.Show();
        await main.InitializeAsync();
        window.UpdateLayout();
        return (window, main);
    }

    private static T Find<T>(MainWindow window, string view, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<ReferenceListView>().Single(list => list.Name == view)
            .GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>Enregistre l'écran si RETRODEEPINVENTORY_SCREENSHOTS désigne un dossier.</summary>
    private static void SaveScreenshot(MainWindow window)
    {
        var folder = Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS");
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (!string.IsNullOrEmpty(folder))
        {
            frame.Save(Path.Combine(folder, "listes.png"), PngBitmapEncoderOptions.Default);
        }
    }
}
