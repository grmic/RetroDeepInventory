using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Exchange;

/// <summary>Import en deux temps : vérifier le fichier, puis remplacer la collection après accord.</summary>
public sealed partial class ImportViewModel(ICollectionImport import, IPlatformServices platform, ILogger logger) : ObservableObject
{
    private AttachmentSource? _file;
    private VerifiedImport? _verified;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private string? _password;

    [ObservableProperty]
    private bool _needsPassword;

    [ObservableProperty]
    private string? _question;

    /// <summary>Indique si une fiche modifiée serait perdue.</summary>
    public Func<bool> HasUnsavedChanges { get; init; } = () => false;

    /// <summary>Recharge les écrans après le remplacement.</summary>
    public Func<Task> Reload { get; init; } = () => Task.CompletedTask;

    [RelayCommand]
    private Task ChooseAsync() => GuardAsync(async () =>
    {
        Reset();
        _file = await platform.PickArchiveAsync();
        if (_file is not null)
        {
            await CheckAsync();
        }
    });

    [RelayCommand]
    private Task VerifyAsync() => GuardAsync(CheckAsync);

    [RelayCommand]
    private Task ReplaceAsync() => GuardAsync(async () =>
    {
        if (_verified is not { } verified)
        {
            return;
        }

        if (HasUnsavedChanges())
        {
            Message = Texts.Get("Import_UnsavedChanges");
            return;
        }

        var missing = await import.ReplaceCollectionAsync(verified);
        Reset();
        await Reload();
        Message = missing == 0 ? Texts.Get("Import_Done") : Texts.Format("Import_DoneWithMissing", missing);
    });

    [RelayCommand]
    private void Reset()
    {
        _verified?.Dispose();
        _verified = null;
        _file = null;
        Question = null;
        Password = null;
        NeedsPassword = false;
        Message = null;
    }

    private async Task CheckAsync()
    {
        if (_file is not { } file)
        {
            return;
        }

        Message = Texts.Get("Import_Checking");
        try
        {
            await using var content = await file.OpenAsync();
            _verified = await import.VerifyAsync(content, Password);
            Message = null;
            NeedsPassword = false;
            Question = Texts.Format("Import_Confirm", _verified.Machines, _verified.Peripherals, _verified.Software, _verified.Works);
        }
        catch (ImportRejectedException exception)
        {
            LogRejection(logger, exception);
            NeedsPassword = exception.Problem is ImportProblem.PasswordRequired or ImportProblem.WrongPassword;
            Message = Describe(exception.Problem);
        }
    }

    internal static string Describe(ImportProblem problem) => Texts.Get(problem switch
    {
        ImportProblem.PasswordRequired => "Import_PasswordRequired",
        ImportProblem.WrongPassword => "Import_WrongPassword",
        ImportProblem.TooLarge => "Import_TooLarge",
        ImportProblem.NewerVersion => "Import_NewerVersion",
        ImportProblem.UnsafeContent => "Import_Unsafe",
        _ => "Import_NotAnExport",
    });

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // Une erreur de disque ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Import_Failed");
        }
    }

    [LoggerMessage(LogLevel.Warning, "Import refusé")]
    private static partial void LogRejection(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "Échec de l'import")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
