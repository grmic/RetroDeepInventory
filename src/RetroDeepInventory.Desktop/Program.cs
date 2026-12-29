using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.EmbeddedAi;
using RetroDeepInventory.Files;
using RetroDeepInventory.Online;
using RetroDeepInventory.Pdf;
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
            .AddSqliteDataModule()
            .AddFilesModule(DataFolder.Resolve())
            .AddOnlineModule()
            .AddEmbeddedAiModule()
            .AddPdfModule()
            .AddUiModule()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        AppLanguage.Use(AppLanguage.Resolve(services.GetRequiredService<AppSettings>().Language, CultureInfo.CurrentUICulture));
        return AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
