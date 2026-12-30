using System.ComponentModel;
using Avalonia.Controls;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class HardwarePageView : UserControl
{
    private const double PaneMinWidth = 280;
    private HardwarePageViewModel? _page;

    public HardwarePageView()
    {
        InitializeComponent();
        Table.OpenRequested += (_, _) => _page?.EditRowCommand.Execute(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _page?.PropertyChanged -= OnPagePropertyChanged;
        _page = DataContext as HardwarePageViewModel;
        _page?.PropertyChanged += OnPagePropertyChanged;
        ArrangePanes();
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is nameof(HardwarePageViewModel.ShowsPane) or nameof(HardwarePageViewModel.ShowsTable))
        {
            ArrangePanes();
        }
    }

    /// <summary>Vue Fiches : liste étroite et fiche. Vue Liste : tableau seul, ou tableau et fiche séparés par un bord à glisser.</summary>
    private void ArrangePanes()
    {
        var (list, gap, record) = _page switch
        {
            { ShowsTable: true, IsEditingRow: false } => (GridLength.Star, 0, new GridLength(0)),
            { ShowsTable: true } => (new GridLength(2, GridUnitType.Star), 24, new GridLength(3, GridUnitType.Star)),
            _ => (new GridLength(300), 24, GridLength.Star),
        };
        var minWidth = _page is { ShowsTable: true, IsEditingRow: true } ? PaneMinWidth : 0;
        Panes.ColumnDefinitions =
        [
            new ColumnDefinition(list) { MinWidth = minWidth },
            new ColumnDefinition(new GridLength(gap)),
            new ColumnDefinition(record) { MinWidth = minWidth },
        ];
    }
}
