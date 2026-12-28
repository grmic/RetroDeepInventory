using System.Globalization;
using System.Text;

namespace RetroDeepInventory.Application;

/// <summary>Recherche sans tenir compte des majuscules ni des accents.</summary>
public static class SearchText
{
    public static string Fold(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var folded = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                folded.Append(char.ToUpperInvariant(character));
            }
        }

        return folded.ToString();
    }

    /// <returns><see langword="true"/> si chaque mot cherché figure dans l'un des textes.</returns>
    public static bool Matches(string? search, params IEnumerable<string?> texts)
    {
        var words = Fold(search).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return true;
        }

        var content = Fold(string.Join('\n', texts));
        return words.All(word => content.Contains(word, StringComparison.Ordinal));
    }
}
