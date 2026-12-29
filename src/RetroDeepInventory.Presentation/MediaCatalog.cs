using RetroDeepInventory.Application.Localization;

namespace RetroDeepInventory.Presentation;

/// <summary>
/// Formats de support proposés à la saisie. La capacité est celle qui reste après formatage par la machine :
/// une même disquette n'a pas la même capacité sur Amiga et sur Atari ST. L'utilisateur peut saisir autre chose.
/// </summary>
public static class MediaCatalog
{
    private static readonly (string Name, string Formats)[] Disks =
    [
        ("Media_ThreeInch", "Media_ThreeInchFormats"),
        ("Media_ThreeHalfInch", "Media_ThreeHalfInchFormats"),
        ("Media_FiveInch", "Media_FiveInchFormats"),
        ("Media_EightInch", "Media_EightInchFormats"),
    ];

    /// <summary>Formats de chaque sorte de disquette.</summary>
    public static IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> FormatsByMedium =>
        [.. Disks.Select(disk => KeyValuePair.Create(Texts.Get(disk.Name), Texts.List(disk.Formats)))];

    /// <summary>
    /// Formats de ce support, reconnu dans toutes les langues : une fiche garde le nom choisi à sa saisie.
    /// Un support inconnu ne propose que les formats déjà saisis.
    /// </summary>
    public static IReadOnlyList<string> FormatsOf(string? medium, IEnumerable<string> alreadyUsed)
    {
        var name = medium?.Trim();
        var formats = Disks
            .Where(disk => AppLanguage.All.Any(language => string.Equals(
                AppLanguage.In(language, () => Texts.Get(disk.Name)), name, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(disk => Texts.List(disk.Formats));
        return [.. formats.Union(alreadyUsed, StringComparer.CurrentCultureIgnoreCase)];
    }
}
