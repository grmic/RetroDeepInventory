using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>Langue proposée pour un ouvrage, à cocher.</summary>
public sealed partial class LanguageChoice(string name) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    private bool _isChosen;
}
