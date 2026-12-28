using Avalonia.Controls;

namespace RetroDeepInventory.UI.Hardware;

public sealed partial class HardwarePageView : UserControl
{
    public HardwarePageView()
    {
        InitializeComponent();
        Table.OpenRequested += (_, row) => (DataContext as HardwarePageViewModel)?.OpenRowCommand.Execute(row);
    }
}
