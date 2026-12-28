using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Localization;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Storage;

/// <summary>Création, ouverture et emplacement des collections.</summary>
public sealed partial class CollectionViewModel(ICollectionManager manager, IPlatformServices platform, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private string? _message;

    public CollectionPaths Paths => manager.Paths;

    /// <summary>Indique si une fiche modifiée serait perdue.</summary>
    public Func<bool> HasUnsavedChanges { get; init; } = () => false;

    /// <summary>Recharge les écrans après un changement de base.</summary>
    public Func<Task> Reload { get; init; } = () => Task.CompletedTask;

    [RelayCommand]
    private Task CreateAsync() => ChangeDatabaseAsync(
        () => platform.PickNewDatabaseAsync(Texts.Get("Storage_NewName")),
        async path =>
        {
            await manager.CreateAsync(path);
            return Texts.Get("Storage_Created");
        });

    [RelayCommand]
    private Task OpenAsync() => ChangeDatabaseAsync(
        platform.PickDatabaseAsync,
        async path =>
        {
            Message = Texts.Get("Import_Checking");
            var missing = await manager.OpenAsync(path);
            return missing == 0 ? Texts.Get("Storage_Opened") : Texts.Format("Storage_OpenedWithMissing", missing);
        });

    [RelayCommand]
    private Task MoveDatabaseAsync() => ChangeDatabaseAsync(
        () => platform.PickNewDatabaseAsync(Path.GetFileName(Paths.Database)),
        async path =>
        {
            await manager.MoveDatabaseAsync(path);
            return Texts.Get("Storage_DatabaseMoved");
        });

    [RelayCommand]
    private Task MoveFilesAsync() => GuardAsync(platform.PickFolderAsync, async folder =>
    {
        var missing = await manager.MoveFilesAsync(folder);
        return missing == 0 ? Texts.Get("Storage_FilesMoved") : Texts.Format("Storage_FilesMovedWithMissing", missing);
    });

    [RelayCommand]
    private Task MoveBackupsAsync() => GuardAsync(platform.PickFolderAsync, folder =>
    {
        manager.MoveBackups(folder);
        return Task.FromResult(Texts.Get("Storage_BackupsMoved"));
    });

    private Task ChangeDatabaseAsync(Func<Task<string?>> choose, Func<string, Task<string>> change)
    {
        if (HasUnsavedChanges())
        {
            Message = Texts.Get("Storage_UnsavedChanges");
            return Task.CompletedTask;
        }

        return GuardAsync(choose, async path =>
        {
            var result = await change(path);
            await Reload();
            return result;
        });
    }

    private async Task GuardAsync(Func<Task<string?>> choose, Func<string, Task<string>> change)
    {
        Message = null;
        try
        {
            if (await choose() is { } path)
            {
                Message = await change(path);
                OnPropertyChanged(nameof(Paths));
            }
        }
        catch (CollectionFileException exception)
        {
            LogRefusal(logger, exception);
            Message = Texts.Format(
                exception.Problem == CollectionFileProblem.Missing ? "Storage_Missing" : "Storage_AlreadyExists", exception.FilePath);
        }
        catch (ImportRejectedException exception)
        {
            LogRefusal(logger, exception);
            Message = exception.Problem == ImportProblem.NotAnExport
                ? Texts.Get("Storage_NotADatabase")
                : ImportViewModel.Describe(exception.Problem);
        }
#pragma warning disable CA1031 // Un dossier protégé ou un disque plein ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Storage_Failed");
        }
    }

    [LoggerMessage(LogLevel.Warning, "Base refusée")]
    private static partial void LogRefusal(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec du changement d'emplacement")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
