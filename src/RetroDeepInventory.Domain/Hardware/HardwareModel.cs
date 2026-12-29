namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Type d'objet de la collection. Un logiciel se range, se prête et se vend comme un appareil.</summary>
public enum HardwareKind
{
    Machine = 1,
    Peripheral = 2,
    Software = 3,
}

/// <summary>Ce qui est commun à tous les exemplaires identiques, par exemple « Commodore 64 ».</summary>
public sealed class HardwareModel
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required HardwareKind Kind { get; init; }

    public required string Name { get; set; }

    /// <summary>Fabricant, ou éditeur d'un logiciel.</summary>
    public string? Manufacturer { get; set; }

    /// <summary>Clé unique par type d'objet, voir <see cref="KeyOf"/>.</summary>
    public required string NormalizedKey { get; set; }

    public int? Year { get; set; }

    public Guid? FamilyId { get; set; }

    public Family? Family { get; set; }

    /// <summary>Catégorie de la machine. Vide pour un périphérique.</summary>
    public Guid? CategoryId { get; set; }

    public Category? Category { get; set; }

    /// <summary>Type du périphérique. Vide pour une machine.</summary>
    public Guid? PeripheralTypeId { get; set; }

    public PeripheralType? PeripheralType { get; set; }

    /// <summary>Jeu, langage, utilitaire. Vide pour un appareil.</summary>
    public Guid? SoftwareTypeId { get; set; }

    public SoftwareType? SoftwareType { get; set; }

    /// <summary>Shoot'em up, traitement de textes. Vide pour un appareil.</summary>
    public Guid? SoftwareGenreId { get; set; }

    public SoftwareGenre? SoftwareGenre { get; set; }

    /// <summary>Prise qui relie le périphérique à la machine. Vide pour une machine.</summary>
    public string? Connector { get; set; }

    public string? Processor { get; set; }

    public string? Memory { get; set; }

    public string? Display { get; set; }

    public string? Sound { get; set; }

    public string? Ports { get; set; }

    public string? BuiltInLanguage { get; set; }

    public List<ModelSpec> Specs { get; init; } = [];

    /// <summary>Familles et machines compatibles. Vide pour une machine.</summary>
    public List<Compatibility> Compatibilities { get; init; } = [];

    public static string KeyOf(string? manufacturer, string name) =>
        $"{ReferenceEntry.Normalize(manufacturer ?? string.Empty)}\n{ReferenceEntry.Normalize(name)}";
}

/// <summary>Caractéristique libre, pour ce que les champs fixes ne prévoient pas.</summary>
public sealed class ModelSpec
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ModelId { get; set; }

    public int Order { get; set; }

    public required string Name { get; init; }

    public required string Value { get; init; }
}
