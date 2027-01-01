using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RetroDeepInventory.Application.Lookup;

/// <summary>
/// Reconnaît un nom malgré une faute de frappe : « Halfe-Life » est « Half-Life ». Un numéro de modèle ou de version
/// doit rester le même, car « PB-300 » n'est pas « PB-3000 », ni « Final Fantasy VI » « Final Fantasy VII ».
/// </summary>
public static partial class NearName
{
    // Un nom plus court ressemble à trop d'autres : « Quake » et « Quaker ».
    private const int MinNameLength = 8;
    private const int MinWordLength = 4;

    /// <summary>Le texte entier est ce nom, à une faute près par mot.</summary>
    public static bool IsSame(string text, string name)
    {
        var (words, expected) = (WordsOf(text), WordsOf(name));
        return IsLongEnough(expected) && words.Count == expected.Count && StartsAt(words, 0, expected);
    }

    /// <summary>Le texte contient ce nom, à une faute près par mot.</summary>
    public static bool IsIn(string text, string name)
    {
        var (words, expected) = (WordsOf(text), WordsOf(name));
        return IsLongEnough(expected)
            && Enumerable.Range(0, Math.Max(0, words.Count - expected.Count + 1)).Any(start => StartsAt(words, start, expected));
    }

    /// <summary>Mots pour un moteur qui accepte « mot~1 », ou <see langword="null"/> si aucun mot du nom ne supporte une faute.</summary>
    public static string? ToTolerantSearch(string? manufacturer, string name) =>
        IsLongEnough(WordsOf(name)) && Word().Matches(name).Any(word => CanDiffer(word.Value))
            ? string.Join(' ', Word().Matches($"{manufacturer} {name}").Select(word => CanDiffer(word.Value) ? $"{word.Value}~1" : word.Value))
            : null;

    private static bool IsLongEnough(List<string> words) => words.Sum(word => word.Length) >= MinNameLength;

    private static bool StartsAt(List<string> words, int start, List<string> expected)
    {
        for (var index = 0; index < expected.Count; index++)
        {
            if (!IsNear(words[start + index], expected[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsNear(string word, string expected) =>
        word == expected || (CanDiffer(word) && CanDiffer(expected) && word[0] == expected[0] && HasOneMistake(word, expected));

    private static bool CanDiffer(string word) => word.Length >= MinWordLength && word.All(char.IsLetter) && !RomanNumber().IsMatch(word);

    /// <summary>Une lettre en trop, en moins ou changée, ou deux lettres voisines inversées.</summary>
    private static bool HasOneMistake(string first, string second)
    {
        var start = first.Zip(second).TakeWhile(pair => pair.First == pair.Second).Count();
        var (left, right) = (first[start..], second[start..]);
        return (left.Length - right.Length) switch
        {
            0 => left[1..] == right[1..] || (left.Length > 1 && left[0] == right[1] && left[1] == right[0] && left[2..] == right[2..]),
            1 => left[1..] == right,
            -1 => left == right[1..],
            _ => false,
        };
    }

    private static List<string> WordsOf(string text) =>
    [
        .. Word().Matches(string.Concat(text.Normalize(NormalizationForm.FormD)
            .Where(letter => letter is not ('\'' or '’') && char.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)))
            .Select(word => word.Value.ToUpperInvariant()),
    ];

    [GeneratedRegex(@"\p{L}+|\p{N}+")]
    private static partial Regex Word();

    [GeneratedRegex("^[IVXLCDM]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RomanNumber();
}
