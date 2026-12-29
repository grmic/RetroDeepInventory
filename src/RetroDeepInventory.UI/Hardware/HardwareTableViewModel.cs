using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Exchange;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Colonne affichée dans la vue Liste.</summary>
public sealed record ListColumn(TableColumn Column, string Label, double Width);

/// <summary>Vue Liste : lignes, et colonnes choisies par l'utilisateur. Les colonnes sont gardées sur cet ordinateur.</summary>
public sealed partial class HardwareTableViewModel : ObservableObject
{
    public const double MinColumnWidth = 40;
    private const double MaxColumnWidth = 2000;

    private readonly HardwareKind _kind;
    private readonly ITableExchange _tables;
    private readonly IPreferences _preferences;
    private int _loadNumber;
    private bool _isChoosing;

    [ObservableProperty]
    private TableRow? _selected;

    [ObservableProperty]
    private IReadOnlyList<ListColumn> _columns;

    public HardwareTableViewModel(HardwareKind kind, ITableExchange tables, IPreferences preferences)
    {
        _kind = kind;
        _tables = tables;
        _preferences = preferences;
        _columns = ReadLayout(preferences.Find(LayoutKey)) ?? DefaultLayout();

        // Le nom reste toujours affiché : sans lui, une ligne ne dit pas de quel objet elle parle.
        Choices = [.. TableColumns.For(kind).Where(column => column != TableColumn.Name)
            .Select(column => new ColumnRow(column, TableLabels.ColumnLabel(column, kind)))];
        ShowChoices();
        foreach (var choice in Choices)
        {
            choice.PropertyChanged += (_, _) => ApplyChoice(choice);
        }
    }

    public ObservableCollection<TableRow> Rows { get; } = [];

    public IReadOnlyList<ColumnRow> Choices { get; }

    private string LayoutKey => $"colonnes.{_kind}";

    public async Task LoadAsync(HardwareFilter filter, bool includesSold)
    {
        // Une recherche lente ne doit pas remplacer le résultat d'une plus récente.
        var number = ++_loadNumber;
        var rows = await _tables.ListAsync(_kind, filter, includesSold, TableLabels.For(_kind));
        if (number != _loadNumber)
        {
            return;
        }

        var selected = Selected?.Id;
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }

        Selected = Rows.FirstOrDefault(row => row.Id == selected);
    }

    /// <summary>Garde l'ordre et les largeurs changés à la souris.</summary>
    public void KeepLayout(IEnumerable<(TableColumn Column, double Width)> shown)
    {
        var layout = shown.Select(item => CreateColumn(item.Column, Math.Round(item.Width))).ToList();
        if (!layout.SequenceEqual(Columns))
        {
            Columns = layout;
            SaveLayout();
        }
    }

    [RelayCommand]
    private void ResetColumns()
    {
        Columns = DefaultLayout();
        SaveLayout();
        ShowChoices();
    }

    private void ApplyChoice(ColumnRow choice)
    {
        if (!_isChoosing)
        {
            Columns = choice.IsChosen
                ? [.. Columns, CreateColumn(choice.Column)]
                : [.. Columns.Where(column => column.Column != choice.Column)];
            SaveLayout();
        }
    }

    private void ShowChoices()
    {
        _isChoosing = true;
        foreach (var choice in Choices)
        {
            choice.IsChosen = Columns.Any(column => column.Column == choice.Column);
        }

        _isChoosing = false;
    }

    private void SaveLayout() => _preferences.Save(LayoutKey, string.Join(
        ';', Columns.Select(column => string.Create(CultureInfo.InvariantCulture, $"{column.Column}={column.Width}"))));

    /// <summary>Lit les colonnes gardées. Une colonne inconnue ou abîmée est ignorée.</summary>
    private List<ListColumn>? ReadLayout(string? text)
    {
        var known = TableColumns.For(_kind);
        var columns = new List<ListColumn>();
        foreach (var parts in (text ?? string.Empty).Split(';').Select(item => item.Split('=')))
        {
            if (parts.Length == 2
                && Enum.TryParse<TableColumn>(parts[0], out var column)
                && known.Contains(column)
                && columns.TrueForAll(other => other.Column != column)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var width)
                && double.IsFinite(width))
            {
                columns.Add(CreateColumn(column, width));
            }
        }

        return columns.Exists(column => column.Column == TableColumn.Name) ? columns : null;
    }

    private List<ListColumn> DefaultLayout()
    {
        TableColumn[] columns = _kind switch
        {
            HardwareKind.Machine =>
            [
                TableColumn.Name, TableColumn.Manufacturer, TableColumn.Year, TableColumn.Family, TableColumn.Condition,
                TableColumn.Working, TableColumn.Location,
            ],
            HardwareKind.Peripheral =>
            [
                TableColumn.Name, TableColumn.Manufacturer, TableColumn.PeripheralType, TableColumn.Connector, TableColumn.Condition,
                TableColumn.Working, TableColumn.Location,
            ],
            _ =>
            [
                TableColumn.Name, TableColumn.Manufacturer, TableColumn.SoftwareType, TableColumn.SoftwareGenre, TableColumn.Compatibilities,
                TableColumn.Medium, TableColumn.MediumCount, TableColumn.Condition, TableColumn.Location,
            ],
        };
        return [.. columns.Select(column => CreateColumn(column))];
    }

    private ListColumn CreateColumn(TableColumn column, double? width = null) => new(
        column,
        TableLabels.ColumnLabel(column, _kind),
        Math.Clamp(width ?? DefaultWidth(column), MinColumnWidth, MaxColumnWidth));

    private static double DefaultWidth(TableColumn column) => column switch
    {
        TableColumn.Name or TableColumn.Specs or TableColumn.Accessories or TableColumn.Modifications or TableColumn.Notes => 220,
        _ => 140,
    };
}
