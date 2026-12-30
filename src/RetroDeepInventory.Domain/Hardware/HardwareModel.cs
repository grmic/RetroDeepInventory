namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Type d'objet de la collection. Un logiciel se range, se prête et se vend comme un appareil.</summary>
public enum HardwareKind
{
    Machine = 1,
    Peripheral = 2,
    Software = 3,

    /// <summary>Livre, fiche technique, magazine, poster.</summary>
    Work = 4,
}

public enum WorkFormat
{
    Paper = 1,
    Digital = 2,
}

/// <summary>Ce qui est commun à tous les exemplaires identiques, par exemple « Commodore 64 ».</summary>
public sealed class HardwareModel
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required HardwareKind Kind { get; init; }

    public required string Name { get; set; }

    /// <summary>Fabricant, ou éditeur d'un logiciel.</summary>
    public Guid? ManufacturerId { get; set; }

    public Manufacturer? Manufacturer { get; set; }

    /// <summary>
    /// Forme comparable du nom, unique par type d'objet et par fabricant. Un logiciel peut la partager entre plusieurs plates-formes :
    /// Pac-Man sur MSX et Pac-Man sur Commodore 64 sont deux modèles. Celle d'un ouvrage contient aussi son édition : voir <see cref="KeyOf"/>.
    /// </summary>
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

    /// <summary>Plate-forme d'un logiciel. Vide pour un appareil.</summary>
    public Guid? PlatformId { get; set; }

    public Platform? Platform { get; set; }

    /// <summary>Jeu, langage, utilitaire. Vide pour un appareil.</summary>
    public Guid? SoftwareTypeId { get; set; }

    public SoftwareType? SoftwareType { get; set; }

    /// <summary>Shoot'em up, traitement de textes. Vide pour un appareil.</summary>
    public Guid? SoftwareGenreId { get; set; }

    public SoftwareGenre? SoftwareGenre { get; set; }

    /// <summary>Livre, magazine, poster. Vide pour les autres objets.</summary>
    public Guid? WorkTypeId { get; set; }

    public WorkType? WorkType { get; set; }

    /// <summary>Auteurs d'un ouvrage.</summary>
    public string? Authors { get; set; }

    /// <summary>Édition d'un livre ou numéro d'un magazine : deux numéros du même titre sont deux modèles.</summary>
    public string? Edition { get; set; }

    public int? PageCount { get; set; }

    /// <summary>Dimensions d'un ouvrage, par exemple « A2 » ou « 21 × 29,7 cm ».</summary>
    public string? Dimensions { get; set; }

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

    /// <summary>Forme comparable du nom, suivie de l'édition d'un ouvrage.</summary>
    public static string KeyOf(HardwareKind kind, string name, string? edition) =>
        kind == HardwareKind.Work && !string.IsNullOrWhiteSpace(edition)
            ? $"{ReferenceEntry.Normalize(name)}\n{ReferenceEntry.Normalize(edition)}"
            : ReferenceEntry.Normalize(name);

    /// <returns>
    /// Vrai si cet objet fonctionne avec la machine : par ses compatibilités ou, pour un logiciel qui ne nomme aucune machine,
    /// par sa plate-forme, comparée à la famille et au nom de la machine.
    /// </returns>
    public bool WorksWith(HardwareModel machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        return Compatibilities.Exists(row => row.Covers(machine))
            || (machine.Kind == HardwareKind.Machine && Platform is { } platform
                && !Compatibilities.Exists(row => row.MachineName is not null)
                && (platform.NormalizedName == machine.Family?.NormalizedName
                    || $" {ReferenceEntry.Normalize($"{machine.Manufacturer?.Name} {machine.Name}")} "
                        .Contains($" {platform.NormalizedName} ", StringComparison.Ordinal)));
    }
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
