using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Updates;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.About;

public sealed partial class AboutViewModel(IReleaseSource releases, IPlatformServices platform, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _hasUpdate;

    public static string Version => AppVersion.Current.ToString();

    public static string Author => "Micg";

    public static string Contact => "grmic@protonmail.com";

    /// <summary>Texte du fichier LICENSE, joint à la compilation.</summary>
    public static string License { get; } = ReadLicense();

    [RelayCommand]
    private async Task CheckForUpdateAsync()
    {
        HasUpdate = false;
        Message = Texts.Get("About_Checking");
        try
        {
            var latest = await releases.FindLatestAsync();
            HasUpdate = latest?.IsNewerThan(AppVersion.Current) == true;
            Message = latest is null
                ? Texts.Get("About_NoRelease")
                : HasUpdate ? Texts.Format("About_UpdateFound", latest) : Texts.Get("About_UpToDate");
        }
#pragma warning disable CA1031 // Sans réseau, l'application doit rester utilisable.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("About_CheckFailed");
        }
    }

    /// <summary>Licences des bibliothèques, dans un fichier livré à côté de l'application.</summary>
    [RelayCommand]
    private Task OpenNoticesAsync() => platform.OpenFileAsync(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.txt"));

    [RelayCommand]
    private Task OpenDownloadPageAsync() => platform.OpenPageAsync(releases.DownloadPage);

    private static string ReadLicense()
    {
        using var content = new StreamReader(typeof(AboutViewModel).Assembly.GetManifestResourceStream("LICENSE")!);
        return content.ReadToEnd();
    }

    [LoggerMessage(LogLevel.Warning, "Recherche de mise à jour impossible")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
