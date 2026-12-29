using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.UI.Localization;

namespace RetroDeepInventory.UI.Hardware;

/// <summary>
/// Supports et formats proposés à la saisie. La capacité est celle qui reste après formatage par la machine :
/// une même disquette n'a pas la même capacité sur Amiga et sur Atari ST. L'utilisateur peut saisir autre chose.
/// </summary>
internal static class MediaCatalog
{
    private static readonly (string Name, string Formats)[] Disks =
    [
        ("Media_ThreeInch", "Media_ThreeInchFormats"),
        ("Media_ThreeHalfInch", "Media_ThreeHalfInchFormats"),
        ("Media_FiveInch", "Media_FiveInchFormats"),
        ("Media_EightInch", "Media_EightInchFormats"),
    ];

    public static IReadOnlyList<string> Media =>
        [.. Texts.List("Media_BeforeDisks"), .. Disks.Select(disk => Texts.Get(disk.Name)), .. Texts.List("Media_AfterDisks")];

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
