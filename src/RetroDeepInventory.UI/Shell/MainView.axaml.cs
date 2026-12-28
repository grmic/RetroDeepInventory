using Avalonia.Controls;

namespace RetroDeepInventory.UI.Shell;

/// <summary>Écran principal, sans fenêtre, pour pouvoir servir aussi dans un navigateur.</summary>
public sealed partial class MainView : UserControl
{
    public MainView() => InitializeComponent();
}
