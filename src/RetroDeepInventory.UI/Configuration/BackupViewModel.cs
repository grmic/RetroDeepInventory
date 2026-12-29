using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

/// <summary>Réglages des sauvegardes automatiques. Chaque choix est gardé aussitôt.</summary>
public sealed partial class BackupViewModel(
    AppSettings settings, IAutomaticBackup backup, ICollectionManager collection, IPlatformServices platform, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private bool _isEnabled = settings.BacksUp;

    [ObservableProperty]
    private Choice<BackupFrequency> _frequency = Frequencies.First(choice => choice.Value == settings.BackupFrequency);

    [ObservableProperty]
    private decimal? _count = settings.BackupCount;

    [ObservableProperty]
    private bool _includesFiles = settings.BackupIncludesFiles;

    [ObservableProperty]
    private string? _message;

    /// <summary>Une sauvegarde qui échoue en silence est pire que pas de sauvegarde : la fenêtre l'annonce.</summary>
    [ObservableProperty]
    private bool _hasFailed;

    public static IReadOnlyList<Choice<BackupFrequency>> Frequencies { get; } =
        [.. Enum.GetValues<BackupFrequency>().Select(frequency => new Choice<BackupFrequency>(frequency, SettingLabels.FrequencyLabel(frequency)))];

    public static decimal MaxCount => AppSettings.MaxBackupCount;

    public string Folder => collection.Paths.Backups;

    public string Last
    {
        get
        {
            try
            {
                return backup.FindLast() is { } date ? Texts.Format("Backup_Last", date) : Texts.Get("Backup_None");
            }
#pragma warning disable CA1031 // Un disque débranché ne doit pas fermer l'application.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogFailure(logger, exception);
                return Texts.Get("Backup_None");
            }
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        settings.BacksUp = value;
        HasFailed = false;
    }

    partial void OnFrequencyChanged(Choice<BackupFrequency> value) => settings.BackupFrequency = value.Value;

    partial void OnCountChanged(decimal? value)
    {
        // Le champ est vide pendant la saisie.
        if (value is { } count)
        {
            settings.BackupCount = (int)count;
        }
    }

    partial void OnIncludesFilesChanged(bool value) => settings.BackupIncludesFiles = value;

    /// <summary>La collection ouverte, ou un réglage dans le navigateur, a pu changer.</summary>
    public void Refresh()
    {
        IsEnabled = settings.BacksUp;
        Frequency = Frequencies.First(choice => choice.Value == settings.BackupFrequency);
        Count = settings.BackupCount;
        IncludesFiles = settings.BackupIncludesFiles;
        OnPropertyChanged(nameof(Folder));
        OnPropertyChanged(nameof(Last));
    }

    /// <summary>Appelé à l'ouverture, puis régulièrement tant que l'application est ouverte.</summary>
    public Task RunIfDueAsync(bool isStartup) => GuardAsync(async () =>
    {
        if (await backup.RunIfDueAsync(isStartup))
        {
            Message = null;
            HasFailed = false;
        }
    });

    [RelayCommand]
    private Task RunAsync() => GuardAsync(async () =>
    {
        Message = Texts.Get("Backup_Running");
        await backup.RunAsync();
        Message = Texts.Get("Backup_Done");
        HasFailed = false;
    });

    [RelayCommand]
    private Task ChangeFolderAsync() => GuardAsync(async () =>
    {
        if (await platform.PickFolderAsync() is { } folder)
        {
            collection.MoveBackups(folder);
            Message = Texts.Get("Storage_BackupsMoved");
        }
    });

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Un disque plein ou débranché ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Backup_Failed");
            HasFailed = true;
        }

        Refresh();
    }

    [LoggerMessage(LogLevel.Error, "Échec de la sauvegarde")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
