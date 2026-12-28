using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace RetroDeepInventory.UI;

/// <summary>Styles communs de l'application.</summary>
public sealed class Theme : Styles
{
    public Theme() => AvaloniaXamlLoader.Load(this);
}
