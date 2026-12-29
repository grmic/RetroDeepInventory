using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Overview;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Overview;

public sealed record CountTile(HardwareKind Kind, string Title, int Count);

/// <summary>Somme des prix, et le nombre d'objets sur lequel elle repose.</summary>
public sealed record MoneyTile(string Title, IReadOnlyList<string> Amounts, string? Basis);

public sealed record OverviewRow(Guid ItemId, HardwareKind Kind, string Name, string Detail, bool IsLate);

public sealed record OverviewSection(string Title, string EmptyText, IReadOnlyList<OverviewRow> Rows)
{
    public string Heading => Rows.Count > 0 ? $"{Title} ({Rows.Count})" : Title;

    public bool IsEmpty => Rows.Count == 0;
}

/// <summary>Résumé de la collection et de ce qui demande une action.</summary>
public sealed partial class OverviewViewModel(IOverviewReader reader, ILogger logger) : ObservableObject
{
    [ObservableProperty]
    private IReadOnlyList<CountTile> _counts = [];

    [ObservableProperty]
    private IReadOnlyList<MoneyTile> _money = [];

    [ObservableProperty]
    private IReadOnlyList<OverviewSection> _sections = [];

    [ObservableProperty]
    private string? _soldNote;

    /// <summary>Ouvre une page, et une fiche si elle est donnée.</summary>
    public Func<HardwareKind, Guid?, Task> Open { get; init; } = (_, _) => Task.CompletedTask;

    public async Task RefreshAsync()
    {
        try
        {
            Show(await reader.ReadAsync(seesPersonalData: true));
        }
#pragma warning disable CA1031 // La page garde ses dernières valeurs si la base ne répond pas.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
        }
    }

    private void Show(CollectionOverview overview)
    {
        Counts = [.. overview.Counts.Select(entry => new CountTile(entry.Key, TableLabels.TitleOf(entry.Key), entry.Value))];
        SoldNote = overview.SoldCount > 0 ? Texts.Format("Overview_Sold", overview.SoldCount) : null;
        MoneyTile Money(string title, IReadOnlyList<MoneyTotal> totals, int count) => new(
            Texts.Get(title),
            count > 0 ? OverviewLabels.Amounts(totals) : [Texts.Get("Overview_NoPrice")],
            count > 0 ? Texts.Format("Overview_Basis", count, overview.Total) : null);
        this.Money =
        [
            Money("Overview_Estimated", overview.Estimated, overview.EstimatedCount),
            Money("Overview_Paid", overview.Paid, overview.PaidCount),
        ];
        static OverviewSection Section(string title, string empty, IReadOnlyList<OverviewEntry> entries, Func<OverviewEntry, string> detail) => new(
            Texts.Get(title), Texts.Get(empty),
            [.. entries.Select(entry => new OverviewRow(entry.ItemId, entry.Kind, entry.Name, detail(entry), entry.IsLate))]);
        Sections =
        [
            Section("Overview_Loans", "Overview_NoLoan", overview.Loans, OverviewLabels.LoanDetail),
            Section("Overview_Faults", "Overview_NoFault", overview.Faults, OverviewLabels.FaultDetail),
            Section("Overview_Upkeeps", "Overview_NoUpkeep", overview.Upkeeps, OverviewLabels.UpkeepDetail),
        ];
    }

    [RelayCommand]
    private Task OpenPageAsync(CountTile tile) => Open(tile.Kind, null);

    [RelayCommand]
    private Task OpenItemAsync(OverviewRow row) => Open(row.Kind, row.ItemId);

    [LoggerMessage(LogLevel.Error, "Échec du tableau de bord")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
