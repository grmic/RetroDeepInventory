using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI;

public sealed partial class App(IServiceProvider services) : Avalonia.Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override async void OnFrameworkInitializationCompleted()
    {
        var main = services.GetRequiredService<MainViewModel>();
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
