using System.Collections;
using System.Globalization;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Domain.Hardware;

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

    private static readonly IComparer<object?> ByRarity = Comparer<object?>.Create((x, y) => RankOf(x).CompareTo(RankOf(y)));

    /// <summary>La rareté se trie par degré, de « Non » à « Introuvable ». Les autres colonnes suivent <see cref="Order"/>.</summary>
    public static IComparer<object?> OrderOf(TableColumn column) => column == TableColumn.Rarity ? ByRarity : Order;

    private static Rarity RankOf(object? label) =>
        Enum.GetValues<Rarity>().FirstOrDefault(rarity => HardwareLabels.RarityLabel(rarity).Equals(label));

    public static string? Write(object? value) => value switch
    {
        DateOnly date => date.ToString("d", CultureInfo.CurrentCulture),
        decimal number => number.ToString("N2", CultureInfo.CurrentCulture),
        int number => number.ToString(CultureInfo.CurrentCulture),
        string text => text.ReplaceLineEndings(" "),
        _ => null,
    };
}
