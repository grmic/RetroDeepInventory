using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.UI;

namespace RetroDeepInventory.Desktop;

/// <summary>Assemble les modules et lance l'interface.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddConsole().SetMinimumLevel(LogLevel.Warning))
            .AddApplicationModule()
            .AddSqliteDataModule(Path.Combine(DataFolder.Resolve(), "collection.db"))
            .AddUiModule()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        return AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
