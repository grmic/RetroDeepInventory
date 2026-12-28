using Avalonia.Controls;
using RetroDeepInventory.Application;

namespace RetroDeepInventory.UI;

/// <summary>Auto-complétion sans tenir compte des majuscules ni des accents, sur chaque mot saisi.</summary>
public static class AccentInsensitiveFilter
{
    public static AutoCompleteFilterPredicate<string?> Instance { get; } =
        (search, suggestion) => SearchText.Matches(search, suggestion);
}
