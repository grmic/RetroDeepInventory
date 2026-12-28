namespace RetroDeepInventory.Application.Storage;

/// <summary>Listes proposées au premier lancement. L'utilisateur peut ensuite tout modifier.</summary>
public static class StarterLists
{
    public static IReadOnlyList<string> Families { get; } =
    [
        "Acorn", "Amstrad", "Apple", "Atari", "Commodore", "IBM PC et compatibles",
        "MSX", "Nintendo", "Sega", "Sinclair", "Tandy", "Texas Instruments", "Thomson",
    ];

    /// <summary>Catégories de machines.</summary>
    public static IReadOnlyList<string> Categories { get; } =
    [
        "Calculatrice", "Console de jeux", "Console portable", "Machine avec émulation",
        "Micro-ordinateur", "Ordinateur portable", "Station de travail",
    ];

    public static IReadOnlyList<string> PeripheralTypes { get; } =
    [
        "Carte d’extension", "Clavier", "Disque dur", "Extension mémoire", "Haut-parleurs", "Imprimante", "Lecteur de cassettes",
        "Lecteur de CD-ROM", "Lecteur de disquettes", "Manette ou joystick", "Modem", "Moniteur", "Scanner", "Souris",
        "Stylet ou crayon optique", "Tablette graphique",
    ];

    /// <summary>États, du meilleur au moins bon.</summary>
    public static IReadOnlyList<string> Conditions { get; } =
        ["Neuf", "Comme neuf", "Très bon", "Bon", "Usé", "Abîmé", "Pour pièces"];
}
