namespace RetroDeepInventory.Application.Hardware;

/// <summary>Langues d'un ouvrage. La fiche les garde dans un seul texte : « Français, Anglais ».</summary>
public static class WorkLanguages
{
    private static readonly char[] Separators = [',', ';', '|', '/', '\n', '\r'];

    public static IReadOnlyList<string> Split(string? languages) =>
        [.. (languages ?? string.Empty).Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)];

    /// <returns>Les langues sans doublon, ou <see langword="null"/> s'il n'y en a aucune.</returns>
    public static string? Join(IEnumerable<string?> languages) =>
        string.Join(", ", Split(string.Join(',', languages))) is { Length: > 0 } text ? text : null;
}
