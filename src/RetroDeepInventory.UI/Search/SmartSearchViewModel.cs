using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Search;

#pragma warning disable CA1001 // SearchAsync ferme lui-même chaque demande, à sa fin.
/// <summary>Recherche écrite comme une phrase. L'IA propose des critères, et ils restent visibles.</summary>
public sealed partial class SmartSearchViewModel(
    HardwareKind kind, INaturalSearch search, AppSettings settings, ILogger logger) : ObservableObject
#pragma warning restore CA1001
{
    private CancellationTokenSource? _work;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter))]
    private HardwareFilter? _filter;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _needsModel;

    [ObservableProperty]
    private string? _message;

    /// <summary>Ouvre les réglages de l'IA.</summary>
    public Action OpenAiSettings { get; init; } = () => { };

    public ObservableCollection<FilterChip> Chips { get; } = [];

    public bool HasFilter => Filter is not null;

    /// <summary>Tant qu'aucun critère n'est compris, la recherche par mots reste affichée.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SearchAsync(string? sentence)
    {
        Close();
        if (string.IsNullOrWhiteSpace(sentence))
        {
            Message = Texts.Get("Search_WriteFirst");
            return;
        }

        if (settings.Ai is not { } server)
        {
            NeedsModel = true;
            return;
        }

        using var work = _work = new CancellationTokenSource();
        IsBusy = true;
        try
        {
            var found = await search.UnderstandAsync(kind, sentence, server, cancellationToken: work.Token);
            if (_work == work)
            {
                Message = found == HardwareFilter.Empty ? Texts.Get("Search_NotUnderstood") : null;
                Filter = found == HardwareFilter.Empty ? null : found;
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
            // Une nouvelle recherche ou l'utilisateur a pris le relais.
        }
#pragma warning disable CA1031 // Une panne de l'IA laisse la recherche par mots disponible.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            if (_work == work)
            {
                Message = $"{LookupLabels.Describe((exception as LookupException)?.Problem, isAi: true)} {Texts.Get("Search_WordsInstead")}";
            }
        }
        finally
        {
            if (_work == work)
            {
                _work = null;
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private void Remove(FilterChip chip) => Filter = chip.Without == HardwareFilter.Empty ? null : chip.Without;

    [RelayCommand]
    private void ShowAiSettings()
    {
        Close();
        OpenAiSettings();
    }

    /// <summary>Revient à la recherche par mots.</summary>
    [RelayCommand]
    private void Close()
    {
        _work?.Cancel();
        _work = null;
        IsBusy = false;
        NeedsModel = false;
        Message = null;
        Filter = null;
    }

    partial void OnFilterChanged(HardwareFilter? value)
    {
        Chips.Clear();
        foreach (var chip in value is null ? [] : FilterChip.For(kind, value))
        {
            Chips.Add(chip);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec d'une recherche avec l'IA")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
