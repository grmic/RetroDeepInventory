using System.Collections;
using System.Globalization;

namespace RetroDeepInventory.Presentation;

/// <summary>Cases de la vue Liste, écrites et triées dans la langue de l'interface.</summary>
public static class TableCells
{
    /// <summary>Trie les nombres et les dates par valeur, et les textes selon la langue. Une case vide vient en premier.</summary>
    public static IComparer<object?> Order { get; } = Comparer<object?>.Create((x, y) => (x, y) switch
    {
        (string left, string right) => CultureInfo.CurrentCulture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase),
        _ => Comparer.Default.Compare(x, y),
    });

    public static string? Write(object? value) => value switch
    {
        DateOnly date => date.ToString("d", CultureInfo.CurrentCulture),
        decimal number => number.ToString("N2", CultureInfo.CurrentCulture),
        int number => number.ToString(CultureInfo.CurrentCulture),
        string text => text.ReplaceLineEndings(" "),
        _ => null,
    };
}
