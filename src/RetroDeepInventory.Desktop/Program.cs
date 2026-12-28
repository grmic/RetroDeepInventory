using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Files;
using RetroDeepInventory.Online;
using RetroDeepInventory.UI;

namespace RetroDeepInventory.Desktop;

/// <summary>Assemble les modules et lance l'interface.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Seule langue disponible pour le moment. Les nombres et les dates suivent le système.
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("fr");

        var data = DataFolder.Resolve();
        using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddConsole().SetMinimumLevel(LogLevel.Warning))
            .AddApplicationModule()
            .AddSqliteDataModule(Path.Combine(data, "collection.db"))
            .AddFilesModule(Path.Combine(data, "fichiers"))
            .AddOnlineModule()
            .AddUiModule()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        return AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
