using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Lookup;

/// <summary>Champs d'une fiche qu'une recherche peut proposer.</summary>
public enum FactField
{
    Manufacturer,
    Year,
    Family,
    Category,
    PeripheralType,
    SoftwareType,
    SoftwareGenre,
    Connector,
    Processor,
    Memory,
    Display,
    Sound,
    BuiltInLanguage,
    Ports,
}

/// <summary>Ce que la recherche reçoit de la fiche. Aucune donnée personnelle n'y figure.</summary>
public sealed record FactQuery(HardwareKind Kind, string Name, string? Manufacturer)
{
    /// <summary>Choix possibles des champs qui viennent d'une liste de l'utilisateur.</summary>
    public IReadOnlyDictionary<FactField, IReadOnlyList<string>> Choices { get; init; } =
        new Dictionary<FactField, IReadOnlyList<string>>();

    /// <summary>Valeurs déjà dans la fiche. L'IA locale les reçoit, un site Internet jamais.</summary>
    public IReadOnlyDictionary<FactField, string> Known { get; init; } = new Dictionary<FactField, string>();

    /// <summary>Garde les champs remplis de la fiche.</summary>
    public static IReadOnlyDictionary<FactField, string> KnownFrom(HardwareKind kind, Func<FactField, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return FactFields.For(kind)
            .Select(field => (Field: field, Value: read(field)?.Trim()))
            .Where(fact => !string.IsNullOrEmpty(fact.Value))
            .ToDictionary(fact => fact.Field, fact => fact.Value!);
    }
}

/// <summary>Valeurs trouvées, jamais écrites dans la fiche sans l'accord de l'utilisateur.</summary>
public sealed record FactSheet(IReadOnlyDictionary<FactField, string> Facts)
{
    /// <summary>L'IA dit ne pas connaître l'objet : elle n'a donc rien proposé.</summary>
    public bool IsUnknown { get; init; }

    /// <summary>L'IA dit connaître mal l'objet : aucune valeur ne doit être acceptée d'avance.</summary>
    public bool IsUncertain { get; init; }

    /// <summary>Champs lus sur la photo.</summary>
    public IReadOnlyCollection<FactField> FromPhoto { get; init; } = [];

    /// <summary>L'IA ne connaît pas l'objet : elle a seulement lu la photo.</summary>
    public bool IsOnlyFromPhoto { get; init; }

    /// <summary>Une valeur douteuse ne doit pas être acceptée d'avance.</summary>
    public bool IsDoubtful(FactField field) => IsUncertain && !FromPhoto.Contains(field);
}

public static class FactFields
{
    // Une IA ou un article laisse parfois la ponctuation de sa liste : « :Konami ».
    private static readonly char[] Separators = [' ', ',', ';', ':', '=', '*', '•', '·', '-', '–', '—'];

    public static IReadOnlyList<FactField> For(HardwareKind kind) => kind switch
    {
        HardwareKind.Machine =>
        [
            FactField.Manufacturer, FactField.Year, FactField.Family, FactField.Category, FactField.Processor, FactField.Memory,
            FactField.Display, FactField.Sound, FactField.BuiltInLanguage, FactField.Ports,
        ],
        HardwareKind.Peripheral =>
        [
            FactField.Manufacturer, FactField.Year, FactField.Family, FactField.PeripheralType, FactField.Connector, FactField.Display,
            FactField.Sound, FactField.Ports,
        ],

        // Aucune recherche ne remplit encore la fiche d'un ouvrage.
        HardwareKind.Work => [],
        _ => [FactField.Manufacturer, FactField.Year, FactField.SoftwareType, FactField.SoftwareGenre],
    };

    /// <summary>
    /// Nettoie une valeur reçue. Rend <see langword="null"/> si elle ne convient pas au champ :
    /// année impossible, ou famille absente de la liste de l'utilisateur.
    /// </summary>
    public static string? Clean(FactField field, string? value, FactQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var text = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        text = new string([.. text.Where(letter => !char.IsControl(letter))]).Trim(Separators);
        if (text.Length == 0)
        {
            return null;
        }

        if (field == FactField.Year)
        {
            return int.TryParse(text, out var year) && year >= HardwareValidator.MinYear && year <= HardwareValidator.MaxYear ? text : null;
        }

        var hasChoices = query.Choices.TryGetValue(field, out var choices);
        if (field == FactField.SoftwareGenre)
        {
            // Un genre absent de la liste reste proposé : l'utilisateur confirme sa création à l'enregistrement.
            var parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var genre = parts.Select(part => GenreNames.Find(part, choices ?? [])).FirstOrDefault(found => found is not null) ?? parts[0];
            return genre.Length <= ReferenceEntry.MaxNameLength ? genre : null;
        }

        if (hasChoices)
        {
            return choices!.FirstOrDefault(choice => ReferenceEntry.Normalize(choice) == ReferenceEntry.Normalize(text));
        }

        return text.Length <= HardwareValidator.MaxShortText ? text : text[..(HardwareValidator.MaxShortText - 1)].TrimEnd() + "…";
    }
}
