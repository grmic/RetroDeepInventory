using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

/// <summary>Clé du service de recherche. Une clé enregistrée n'est plus jamais affichée.</summary>
public sealed partial class WebSearchViewModel(WebSearchKey key, AppSettings settings, IPlatformServices platform, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string? _input;

    /// <summary>L'utilisateur a lu ce qui part sur Internet. Demandé pour chaque nouvelle clé.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _hasAccepted;

    [ObservableProperty]
    private string? _message;

    public static int MaxLength => WebSearchKey.MaxLength;

    public string Status => LookupLabels.SearchStatus(settings.WebSearchKey is not null);

    public bool HasKey => settings.WebSearchKey is not null;

    private bool CanSave => HasAccepted && !string.IsNullOrWhiteSpace(Input);

    /// <summary>La clé a pu changer depuis le navigateur.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasKey));
        RemoveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        Message = Texts.Get("WebSearch_Checking");
        try
        {
            Message = LookupLabels.Describe(await key.ChangeAsync(Input));
            (Input, HasAccepted) = (null, false);
        }
#pragma warning disable CA1031 // Une panne du réseau ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = LookupLabels.DescribeSearch((exception as LookupException)?.Problem);
        }

        Refresh();
    }

    [RelayCommand(CanExecute = nameof(HasKey))]
    private void Remove()
    {
        key.Remove();
        Message = null;
        Refresh();
    }

    [RelayCommand]
    private Task OpenSiteAsync() => platform.OpenPageAsync(LookupLabels.SearchSite);

    [LoggerMessage(LogLevel.Warning, "Échec de la vérification de la clé de recherche")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
