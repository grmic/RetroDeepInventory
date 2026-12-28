using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI;

public sealed partial class App(IServiceProvider services) : Avalonia.Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override async void OnFrameworkInitializationCompleted()
    {
        var main = services.GetRequiredService<MainViewModel>();

        // macOS place cette commande dans le menu de l'application, en haut de l'écran.
        NativeMenu.SetMenu(this, new NativeMenu
        {
            new NativeMenuItem(Texts.Get("About_MenuItem")) { Command = main.ShowAboutCommand },
            new NativeMenuItem(Texts.Get("Settings_MenuItem"))
            {
                Command = main.ShowSettingsCommand,
                Gesture = new KeyGesture(Key.OemComma, KeyModifiers.Meta),
            },
        });
        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { DataContext = main };
                break;
            case ISingleViewApplicationLifetime single:
                single.MainView = new MainView { DataContext = main };
                break;
        }

        base.OnFrameworkInitializationCompleted();
        await main.InitializeAsync();
    }
}
