using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Hardware;

namespace RetroDeepInventory.Application.Lookup;

/// <summary>Genres de logiciel proposés au départ, et leurs autres noms : Wikipédia écrit « horizontal scrolling shooter » pour un shoot'em up.</summary>
internal static partial class GenreNames
{
    private static readonly Genre[] Known =
    [
        new("Action", "Action"),
        new("Action-aventure", "Action-adventure"),
        new("Aventure", "Adventure", "graphic adventure", "text adventure", "interactive fiction", "point and click"),
        new("Base de données", "Database", "DBMS", "SGBD"),
        new("Beat'em up", "Beat 'em up", "beat them all"),
        new("Combat", "Fighting", "versus fighting"),
        new("Communication", "Communication", "terminal emulator", "émulateur de terminal"),
        new("Compilateur", "Compiler"),
        new("Comptabilité", "Accounting"),
        new("Copie et sauvegarde", "Copy and backup", "disk copying"),
        new("Course", "Racing"),
        new("Dessin", "Drawing", "raster graphics editor", "bitmap graphics editor", "éditeur d'images"),
        new("Gestion de fichiers", "File management", "file manager", "gestionnaire de fichiers"),
        new("Interpréteur", "Interpreter"),
        new("Jeu de rôle", "Role-playing", "RPG"),
        new("Jeu de société", "Board game", "computer chess", "jeu d'échecs"),
        new("Labyrinthe", "Maze"),
        new("Mise en page", "Desktop publishing", "desktop publisher", "PAO", "publication assistée par ordinateur"),
        new("Plateforme", "Platform", "platformer", "plates-formes"),
        new("Réflexion", "Puzzle", "casse-tête"),
        new("Séquenceur musical", "Music sequencer", "séquenceur"),
        new("Shoot'em up", "Shoot 'em up", "shoot them up", "shmup", "scrolling shooter", "fixed shooter"),
        new("Simulation", "Simulation", "flight simulator", "simulateur de vol"),
        new("Sport", "Sports"),
        new("Stratégie", "Strategy", "wargame"),
        new("Tableur", "Spreadsheet"),
        new("Tir à la première personne", "First-person shooter", "FPS"),
        new("Traitement de textes", "Word processing", "word processor", "traitement de texte"),
    ];

    public static IReadOnlyList<string> French { get; } = [.. Known.Select(genre => genre.French)];

    public static IReadOnlyList<string> English { get; } = [.. Known.Select(genre => genre.English).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();

    /// <returns>Le nom du genre et les autres façons de l'écrire.</returns>
    public static IReadOnlyList<string> NamesOf(string genre)
    {
        var key = KeyOf(genre);
        return [genre, .. Known.Where(known => known.Names.Any(name => KeyOf(name) == key)).SelectMany(known => known.Names)];
    }

    /// <returns>Le genre de la liste que nomme ce texte. Le nom le plus long l'emporte : il est le plus précis.</returns>
    public static string? Find(string text, IEnumerable<string> genres)
    {
        var words = $" {KeyOf(text)} ";
        return genres
            .SelectMany(genre => NamesOf(genre).Select(name => (Genre: genre, Key: KeyOf(name))))
            .Where(name => name.Key.Length > 0 && words.Contains($" {name.Key} ", StringComparison.Ordinal))
            .OrderByDescending(name => name.Key.Length)
            .Select(name => name.Genre)
            .FirstOrDefault();
    }

    // « Shoot'em up » et « Shoot 'em up » donnent la même clé.
    private static string KeyOf(string text) => string.Join(' ', Word().Matches(SearchText.Fold(text)).Select(match => match.Value));

    private sealed record Genre(string French, string English, params string[] Others)
    {
        public IEnumerable<string> Names => [French, English, .. Others];
    }
}
