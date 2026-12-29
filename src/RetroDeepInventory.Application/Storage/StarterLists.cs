using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Storage;

/// <summary>Listes d'une nouvelle base, dans la langue de l'interface. L'utilisateur peut ensuite tout modifier.</summary>
public static class StarterLists
{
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

    /// <summary>États, du meilleur au moins bon.</summary>
    public static IReadOnlyList<string> Conditions => AppLanguage.IsEnglish
        ? ["New", "Like new", "Very good", "Good", "Worn", "Damaged", "For parts"]
        : ["Neuf", "Comme neuf", "Très bon", "Bon", "Usé", "Abîmé", "Pour pièces"];
}
