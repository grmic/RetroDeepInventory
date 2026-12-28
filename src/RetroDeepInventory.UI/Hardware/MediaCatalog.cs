namespace RetroDeepInventory.UI.Hardware;

/// <summary>
/// Supports et formats proposés à la saisie. La capacité est celle qui reste après formatage par la machine :
/// une même disquette n'a pas la même capacité sur Amiga et sur Atari ST. L'utilisateur peut saisir autre chose.
/// </summary>
internal static class MediaCatalog
{
    private const string Disk3 = "Disquette 3 pouces";
    private const string Disk35 = "Disquette 3,5 pouces";
    private const string Disk525 = "Disquette 5,25 pouces";
    private const string Disk8 = "Disquette 8 pouces";

    public static IReadOnlyList<string> Media { get; } =
        ["Cassette", "Cartouche", Disk3, Disk35, Disk525, Disk8, "CD-ROM", "Carte perforée", "Listing imprimé", "Fichier"];

    private static readonly Dictionary<string, string[]> Formats = new(StringComparer.CurrentCultureIgnoreCase)
    {
        [Disk3] =
        [
            "Amstrad CPC données, 178 Ko par face", "Amstrad CPC système, 169 Ko par face", "Amstrad PCW et Spectrum +3, 173 Ko par face",
            "Amstrad PCW double densité, 706 Ko",
        ],
        [Disk35] =
        [
            "Amiga double densité, 880 Ko", "Amiga haute densité, 1760 Ko", "Atari ST simple face, 360 Ko", "Atari ST double face, 720 Ko",
            "PC double densité, 720 Ko", "PC haute densité, 1,44 Mo", "PC extra-haute densité, 2,88 Mo", "Macintosh simple face, 400 Ko",
            "Macintosh double face, 800 Ko", "Macintosh haute densité, 1,44 Mo", "Apple II, 800 Ko", "Commodore 1581, 800 Ko",
            "MSX simple face, 360 Ko", "MSX double face, 720 Ko", "Acorn Archimedes, 800 Ko", "Thomson simple face, 320 Ko",
            "Thomson double face, 640 Ko",
        ],
        [Disk525] =
        [
            "Commodore 1541, 170 Ko par face", "Commodore 1571 double face, 340 Ko", "Apple II 13 secteurs, 113 Ko par face",
            "Apple II 16 secteurs, 140 Ko par face", "Atari 8 bits simple densité, 90 Ko", "Atari 8 bits densité améliorée, 130 Ko",
            "Atari 8 bits double densité, 180 Ko", "PC simple face, 160 Ko", "PC simple face, 180 Ko", "PC double face, 320 Ko", "PC double face, 360 Ko",
            "PC haute densité, 1,2 Mo", "BBC Micro 40 pistes, 100 Ko", "BBC Micro 80 pistes, 200 Ko", "Thomson simple densité, 80 Ko",
            "Thomson double densité, 320 Ko",
        ],
        [Disk8] = ["Simple face, 250 Ko", "Double face double densité, 1232 Ko"],
    };

    /// <summary>Formats de ce support. Un support inconnu ne propose que les formats déjà saisis.</summary>
    public static IReadOnlyList<string> FormatsOf(string? medium, IEnumerable<string> alreadyUsed) =>
        [.. (Formats.GetValueOrDefault(medium?.Trim() ?? string.Empty) ?? []).Union(alreadyUsed, StringComparer.CurrentCultureIgnoreCase)];
}
