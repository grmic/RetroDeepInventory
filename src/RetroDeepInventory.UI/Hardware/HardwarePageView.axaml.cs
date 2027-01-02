using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class HardwarePageView : UserControl
{
    private const double PaneMinWidth = 280;
    private HardwarePageViewModel? _page;
    private IInputElement? _focusedBeforePhoto;

    public HardwarePageView()
    {
        InitializeComponent();
        Table.OpenRequested += (_, _) => _page?.EditRowCommand.Execute(null);
        Table.PhotoRequested += (_, row) => _page?.EnlargeRowPhotoCommand.Execute(row);

        // Le deuxième clic d'un double-clic sur la vignette arrive ici : il ne doit pas refermer la photo.
        LargePhotoPanel.PointerPressed += (_, press) =>
        {
            press.Handled = true;
            if (press.ClickCount == 1)
            {
                _page?.CloseLargePhotoCommand.Execute(null);
            }
        };
        LargePhotoPanel.KeyDown += (_, press) =>
        {
            if (press.Key == Key.Escape)
            {
                press.Handled = true;
                _page?.CloseLargePhotoCommand.Execute(null);
            }
        };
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

        if (change.PropertyName == nameof(HardwarePageViewModel.LargePhoto))
        {
            MoveFocus(toPhoto: _page?.LargePhoto is not null);
        }
    }

    /// <summary>Échap et Entrée ferment la photo, puis le clavier revient là où il était.</summary>
    private void MoveFocus(bool toPhoto)
    {
        if (toPhoto)
        {
            _focusedBeforePhoto = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() => CloseLargePhotoButton.Focus());
            return;
        }

        _focusedBeforePhoto?.Focus();
        _focusedBeforePhoto = null;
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
