using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using RetroDeepInventory.Application.Exchange.Tables;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class HardwareTableView : UserControl
{
    private HardwareTableViewModel? _table;
    private bool _isKeepingLayout;

    public HardwareTableView()
    {
        InitializeComponent();
        Grid.AddHandler(PointerReleasedEvent, (_, _) => KeepLayout(), RoutingStrategies.Bubble, handledEventsToo: true);
        Grid.ColumnReordered += (_, _) => KeepLayout();
        Grid.DoubleTapped += (_, change) =>
        {
            if ((change.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true) is not null)
            {
                RequestOpen();
            }
        };
        Grid.AddHandler(KeyDownEvent, OnGridKeyDown, RoutingStrategies.Tunnel);
    }

    /// <summary>Double-clic ou touche Entrée sur une ligne.</summary>
    public event EventHandler<TableRow>? OpenRequested;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _table?.PropertyChanged -= OnTablePropertyChanged;
        _table = DataContext as HardwareTableViewModel;
        _table?.PropertyChanged += OnTablePropertyChanged;
        ShowColumns();
    }

    private void OnTablePropertyChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(HardwareTableViewModel.Columns) && !_isKeepingLayout)
        {
            ShowColumns();
        }
    }

    private void OnGridKeyDown(object? sender, KeyEventArgs change)
    {
        if (change.Key == Key.Enter)
        {
            change.Handled = true;
            RequestOpen();
        }
    }

    private void RequestOpen()
    {
        if (_table?.Selected is { } row)
        {
            OpenRequested?.Invoke(this, row);
        }
    }

    private void ShowColumns()
    {
        Grid.Columns.Clear();
        foreach (var column in _table?.Columns ?? [])
        {
            Grid.Columns.Add(new DataGridTextColumn
            {
                Header = column.Label,
                Tag = column.Column,
                CanUserSort = true,
                Width = new DataGridLength(column.Width),
                MinWidth = HardwareTableViewModel.MinColumnWidth,
                Binding = new Binding { Converter = new CellText(column.Column), Mode = BindingMode.OneWay },
                CustomSortComparer = new CellComparer(column.Column),
            });
        }
    }

    private void KeepLayout()
    {
        _isKeepingLayout = true;
        _table?.KeepLayout(Grid.Columns.OrderBy(column => column.DisplayIndex)
            .Select(column => ((TableColumn)column.Tag!, column.ActualWidth)));
        _isKeepingLayout = false;
    }

    private sealed class CellText(TableColumn column) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            (value as TableRow)?.Cells.GetValueOrDefault(column) switch
            {
                DateOnly date => date.ToString("d", CultureInfo.CurrentCulture),
                decimal number => number.ToString("N2", CultureInfo.CurrentCulture),
                int number => number.ToString(CultureInfo.CurrentCulture),
                string text => text.ReplaceLineEndings(" "),
                _ => null,
            };

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    /// <summary>Trie les nombres et les dates par valeur, et les textes selon la langue. Une case vide vient en premier.</summary>
    private sealed class CellComparer(TableColumn column) : IComparer
    {
        public int Compare(object? x, object? y) =>
            (Read(x), Read(y)) switch
            {
                (string left, string right) => CultureInfo.CurrentCulture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase),
                var (left, right) => Comparer.Default.Compare(left, right),
            };

        private object? Read(object? row) => (row as TableRow)?.Cells.GetValueOrDefault(column);
    }
}
