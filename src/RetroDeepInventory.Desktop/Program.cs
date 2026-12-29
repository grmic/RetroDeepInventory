using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.EmbeddedAi;
using RetroDeepInventory.Files;
using RetroDeepInventory.Online;
using RetroDeepInventory.Pdf;
using RetroDeepInventory.UI;
using RetroDeepInventory.Web;

namespace RetroDeepInventory.Desktop;

/// <summary>Assemble les modules, puis lance l'interface ou une commande du serveur web.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddConsole().AddFilter<ConsoleLoggerProvider>(null, LogLevel.Warning).SetMinimumLevel(LogLevel.Debug))
            .AddApplicationModule()
            .AddSqliteDataModule()
            .AddFilesModule(DataFolder.Resolve())
            .AddOnlineModule()
            .AddEmbeddedAiModule()
            .AddPdfModule()
            .AddWebModule()
            .AddUiModule()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        AppLanguage.Use(AppLanguage.Resolve(services.GetRequiredService<AppSettings>().Language, CultureInfo.CurrentUICulture));
        DateFormats.Use(services.GetRequiredService<AppSettings>().DateFormat);
        if (ServerCommands.Handles(args))
        {
            return Task.Run(() => services.GetRequiredService<ServerCommands>().RunAsync(args, new ConsoleTerminal(), CancellationToken.None))
                .GetAwaiter().GetResult();
        }

        return AppBuilder.Configure(() => new App(services))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
