using Avalonia.Controls;

namespace RetroDeepInventory.UI.Shell;

public sealed partial class MainWindow : Window
{
    private bool _canClose;

    public MainWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainViewModel main)
        {
            main.CloseConfirmed += (_, _) =>
            {
                _canClose = true;
                Close();
            };
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!_canClose && DataContext is MainViewModel main && !main.RequestClose())
        {
            e.Cancel = true;
        }

        base.OnClosing(e);
    }
}
