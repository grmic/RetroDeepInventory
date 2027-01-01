using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Storage;

/// <summary>Listes d'une nouvelle base, dans la langue de l'interface. L'utilisateur peut ensuite tout modifier.</summary>
public static class StarterLists
{
    /// <summary>Fabricants et éditeurs. Ces noms ne se traduisent pas.</summary>
    public static IReadOnlyList<string> Manufacturers { get; } =
    [
        "Acorn", "Activision", "Amstrad", "Apple", "Atari", "Bandai", "Canon", "Casio", "Coleco", "Commodore", "Compaq", "Electronic Arts",
        "Epson", "Exelvision", "Hewlett-Packard", "Hitachi", "IBM", "Infogrames", "JVC", "Konami", "Loriciels", "Matra", "Mattel",
        "Microsoft", "Mitsubishi", "NEC", "Nintendo", "Ocean", "Olivetti", "Oric", "Panasonic", "Philips", "Psion", "Sanyo", "Sega",
        "Sharp", "Sinclair", "SNK", "Sony", "Spectravideo", "Star", "Tandy", "Texas Instruments", "Thomson", "Toshiba", "Ubisoft", "Yamaha",
    ];

    /// <summary>Systèmes d'exploitation. Ces noms ne se traduisent pas.</summary>
    public static IReadOnlyList<string> OperatingSystems { get; } =
    [
        "AmigaOS", "BeOS", "CP/M", "DR-DOS", "FreeDOS", "GEOS", "Linux", "Mac OS 7", "Mac OS 8", "Mac OS 9", "Mac OS X", "MS-DOS 3.3",
        "MS-DOS 5.0", "MS-DOS 6.22", "MSX-DOS", "NeXTSTEP", "OS/2", "PC-DOS", "RISC OS", "TOS", "Unix", "Windows 2000", "Windows 3.1",
        "Windows 95", "Windows 98", "Windows Me", "Windows NT 4.0", "Windows XP",
    ];

    public static IReadOnlyList<string> Families =>
    [
        "Acorn", "Amstrad", "Apple", "Atari", "Commodore", AppLanguage.IsEnglish ? "IBM PC and compatibles" : "IBM PC et compatibles",
        "MSX", "Nintendo", "Sega", "Sinclair", "Tandy", "Texas Instruments", "Thomson",
    ];

    /// <summary>Catégories de machines.</summary>
    public static IReadOnlyList<string> Categories => AppLanguage.IsEnglish
        ? ["Calculator", "Game console", "Handheld console", "Home computer", "Laptop", "Machine with emulation", "Workstation"]
        :
        [
            "Calculatrice", "Console de jeux", "Console portable", "Machine avec émulation",
            "Micro-ordinateur", "Ordinateur portable", "Station de travail",
        ];

    public static IReadOnlyList<string> PeripheralTypes => AppLanguage.IsEnglish
        ?
        [
            "CD-ROM drive", "Cassette recorder", "Expansion card", "Floppy disk drive", "Graphics tablet", "Hard disk", "Joystick or gamepad",
            "Keyboard", "Memory expansion", "Modem", "Monitor", "Mouse", "Printer", "Scanner", "Speakers", "Stylus or light pen",
        ]
        :
        [
            "Carte d’extension", "Clavier", "Disque dur", "Extension mémoire", "Haut-parleurs", "Imprimante", "Lecteur de cassettes",
            "Lecteur de CD-ROM", "Lecteur de disquettes", "Manette ou joystick", "Modem", "Moniteur", "Scanner", "Souris",
            "Stylet ou crayon optique", "Tablette graphique",
        ];

    public static IReadOnlyList<string> SoftwareTypes => AppLanguage.IsEnglish
        ? ["Demo", "Educational", "Game", "Graphics", "Language", "Music", "Office", "Operating system", "Utility"]
        : ["Bureautique", "Démo", "Éducatif", "Graphisme", "Jeu", "Langage", "Musique", "Système d’exploitation", "Utilitaire"];

    public static IReadOnlyList<string> SoftwareGenres => AppLanguage.IsEnglish ? GenreNames.English : GenreNames.French;

    public static IReadOnlyList<string> WorkTypes => AppLanguage.IsEnglish
        ? ["Book", "Catalogue", "Data sheet", "Document", "Magazine", "Manual", "Poster", "Schematic"]
        : ["Catalogue", "Document", "Fiche technique", "Livre", "Magazine", "Manuel", "Poster", "Schéma"];

    public static IReadOnlyList<string> Platforms =>
    [
        "Acorn Electron", "Amiga", "Amstrad CPC", "Amstrad PCW", "Apple II", "Atari 2600", AppLanguage.IsEnglish ? "Atari 8-bit" : "Atari 8 bits",
        "Atari ST", "BBC Micro", "ColecoVision", "Commodore 64", "Commodore VIC-20", "CP/M", "Game Boy", "Intellivision", "Macintosh",
        "Master System", "Mega Drive", "MS-DOS", "MSX", "MSX2", "NES", "Oric", "Super Nintendo", "Thomson MO", "Thomson TO", "TI-99/4A",
        "TRS-80", "Windows", "ZX Spectrum", "ZX81",
    ];

    public static IReadOnlyList<string> Media => AppLanguage.IsEnglish
        ?
        [
            "3-inch floppy disk", "3.5-inch floppy disk", "5.25-inch floppy disk", "8-inch floppy disk", "Cartridge", "Cassette", "CD-ROM",
            "File", "Memory card", "Printed listing", "Punched card", "Software ROM",
        ]
        :
        [
            "Carte mémoire", "Carte perforée", "Cartouche", "Cassette", "CD-ROM", "Disquette 3 pouces", "Disquette 3,5 pouces",
            "Disquette 5,25 pouces", "Disquette 8 pouces", "Fichier", "Listing imprimé", "ROM logiciel",
        ];

    /// <summary>États, du meilleur au moins bon.</summary>
    public static IReadOnlyList<string> Conditions => AppLanguage.IsEnglish
        ? ["New", "Like new", "Very good", "Good", "Worn", "Damaged", "For parts"]
        : ["Neuf", "Comme neuf", "Très bon", "Bon", "Usé", "Abîmé", "Pour pièces"];
}
