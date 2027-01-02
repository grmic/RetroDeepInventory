using System.Collections;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class HardwareTableView : UserControl
{
    private const double PhotoWidth = 72;
    private const double PhotoHeight = 54;
    private const double PhotoMargin = 4;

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
    public event EventHandler? OpenRequested;

    /// <summary>Clic sur la photo d'une ligne, ou touche Espace sur la ligne choisie.</summary>
    public event EventHandler<TableRow>? PhotoRequested;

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
        if (change.PropertyName is nameof(HardwareTableViewModel.Columns) or nameof(HardwareTableViewModel.ShowsPhoto) && !_isKeepingLayout)
        {
            ShowColumns();
        }

        // Après un enregistrement, la liste est relue : la ligne choisie reste à l'écran.
        if (change.PropertyName == nameof(HardwareTableViewModel.Selected) && _table?.Selected is { } row)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(_table?.Selected, row))
                {
                    Grid.ScrollIntoView(row, null);
                }
            });
        }
    }

    private void OnGridKeyDown(object? sender, KeyEventArgs change)
    {
        if (change.Key == Key.Enter)
        {
            change.Handled = true;
            RequestOpen();
        }
        else if (change.Key == Key.Space && _table?.Selected is { MainPhoto: not null } row)
        {
            change.Handled = true;
            PhotoRequested?.Invoke(this, row);
        }
    }

    private void RequestOpen()
    {
        if (_table?.Selected is not null)
        {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ShowColumns()
    {
        Grid.Columns.Clear();
        var showsPhoto = _table is { ShowsPhoto: true };

        // Figée, la photo reste devant : aucune colonne ne peut être glissée avant elle.
        Grid.FrozenColumnCount = showsPhoto ? 1 : 0;
        Grid.RowHeight = showsPhoto ? PhotoHeight + (2 * PhotoMargin) : double.NaN;
        if (showsPhoto)
        {
            Grid.Columns.Add(CreatePhotoColumn(_table!));
        }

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

    private DataGridTemplateColumn CreatePhotoColumn(HardwareTableViewModel table) => new()
    {
        Header = Texts.Get("Table_Photo"),
        CanUserSort = false,
        CanUserReorder = false,
        CanUserResize = false,
        Width = new DataGridLength(PhotoWidth + (2 * PhotoMargin)),
        CellTemplate = new FuncDataTemplate<TableRow>((_, _) => CreateRowPhoto(table)),
    };

    private RowPhoto CreateRowPhoto(HardwareTableViewModel table)
    {
        var photo = new RowPhoto(table) { Width = PhotoWidth, Height = PhotoHeight, Margin = new Thickness(PhotoMargin) };
        photo.Tapped += (_, _) =>
        {
            if (photo is { Source: not null, DataContext: TableRow row })
            {
                PhotoRequested?.Invoke(this, row);
            }
        };

        // Un double-clic sur la photo la montre en grand, sans ouvrir aussi la fiche.
        photo.DoubleTapped += (_, change) => change.Handled = photo.Source is not null;
        return photo;
    }

    private void KeepLayout()
    {
        _isKeepingLayout = true;
        _table?.KeepLayout(Grid.Columns.Where(column => column.Tag is TableColumn).OrderBy(column => column.DisplayIndex)
            .Select(column => ((TableColumn)column.Tag!, column.ActualWidth)));
        _isKeepingLayout = false;
    }

    /// <summary>Photo de la ligne. La grille réutilise ses lignes : la photo suit la fiche montrée.</summary>
    private sealed class RowPhoto(HardwareTableViewModel table) : Image
    {
        private static readonly Cursor Hand = new(StandardCursorType.Hand);

        protected override async void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Show(null);
            if (DataContext is TableRow row)
            {
                var photo = await table.FindPhotoAsync(row);
                if (ReferenceEquals(DataContext, row))
                {
                    Show(photo);
                }
            }
        }

        private void Show(Bitmap? photo)
        {
            Source = photo;
            Cursor = photo is null ? null : Hand;
            ToolTip.SetTip(this, photo is null ? null : Texts.Get("Photo_Enlarge"));
        }
    }

    private sealed class CellText(TableColumn column) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            TableCells.Write((value as TableRow)?.Cells.GetValueOrDefault(column));

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private sealed class CellComparer(TableColumn column) : IComparer
    {
        public int Compare(object? x, object? y) => TableCells.OrderOf(column).Compare(Read(x), Read(y));

        private object? Read(object? row) => (row as TableRow)?.Cells.GetValueOrDefault(column);
    }
}
