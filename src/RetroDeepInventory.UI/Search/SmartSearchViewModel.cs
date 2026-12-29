using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Exchange;
using RetroDeepInventory.UI.Hardware;
using RetroDeepInventory.UI.Lookup;

namespace RetroDeepInventory.UI.Search;

/// <summary>Critère compris, que l'utilisateur peut retirer.</summary>
public sealed record FilterChip(string Label, HardwareFilter Without);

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
            var found = await search.UnderstandAsync(kind, sentence, server, work.Token);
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
                Message = $"{Texts.Get(FillViewModel.MessageFor((exception as LookupException)?.Problem, isAi: true))} {Texts.Get("Search_WordsInstead")}";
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
        if (value is null)
        {
            return;
        }

        var type = kind switch
        {
            HardwareKind.Machine => TableColumn.Category,
            HardwareKind.Peripheral => TableColumn.PeripheralType,
            _ => TableColumn.SoftwareType,
        };
        AddValue(kind == HardwareKind.Software ? TableColumn.Platform : TableColumn.Family, value.Family, value with { Family = null });
        AddValue(type, value.Category, value with { Category = null });
        AddValue(TableColumn.SoftwareGenre, value.Genre, value with { Genre = null });
        AddValue(TableColumn.Manufacturer, value.Manufacturer, value with { Manufacturer = null });
        AddValue(TableColumn.Medium, value.Medium, value with { Medium = null });
        var isOneYear = value.YearFrom is not null && value.YearFrom == value.YearTo;
        if (isOneYear)
        {
            AddValue(TableColumn.Year, $"{value.YearFrom}", value with { YearFrom = null, YearTo = null });
        }
        else
        {
            Add(value.YearFrom is { } from ? Texts.Format("Search_From", from) : null, value with { YearFrom = null });
            Add(value.YearTo is { } to ? Texts.Format("Search_To", to) : null, value with { YearTo = null });
        }

        AddValue(
            TableColumn.Working,
            HardwareEditorViewModel.WorkingStates.FirstOrDefault(state => state.Value == value.Working)?.Label,
            value with { Working = null });
        AddValue(TableColumn.Condition, value.Condition, value with { Condition = null });
        AddChoice(value.HasOriginalBox, "Search_WithBox", "Search_WithoutBox", value with { HasOriginalBox = null });
        AddChoice(value.IsLent, "Search_Lent", "Search_NotLent", value with { IsLent = null });
        AddChoice(value.IsSold, "Search_Sold", "Search_NotSold", value with { IsSold = null });
        AddValue(TableColumn.Location, value.Location, value with { Location = null });
        Add(value.Words is { } words ? Texts.Format("Search_Words", words) : null, value with { Words = null });
    }

    private void AddValue(TableColumn column, string? text, HardwareFilter without) =>
        Add(text is null ? null : Texts.Format("Search_Value", TableLabels.ColumnLabel(column, kind), text), without);

    private void AddChoice(bool? choice, string yes, string no, HardwareFilter without) =>
        Add(choice is { } chosen ? Texts.Get(chosen ? yes : no) : null, without);

    private void Add(string? label, HardwareFilter without)
    {
        if (label is not null)
        {
            Chips.Add(new FilterChip(label, without));
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec d'une recherche avec l'IA")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
