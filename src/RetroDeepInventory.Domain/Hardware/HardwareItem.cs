namespace RetroDeepInventory.Domain.Hardware;

public enum WorkingState
{
    Unknown = 0,
    Working = 1,
    PartlyWorking = 2,
    NotWorking = 3,
}

public enum Rarity
{
    NotSpecified = 0,
    No = 1,
    Yes = 2,
    Rare = 3,
    VeryRare = 4,
    Unobtainable = 5,
}

/// <summary>Exemplaire possédé : une machine, un périphérique, un logiciel ou un ouvrage précis de la collection.</summary>
public sealed class HardwareItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid ModelId { get; set; }

    public HardwareModel? Model { get; set; }

    /// <summary>Toute la fiche est une donnée personnelle : elle est exclue en entier là où les données personnelles le sont.</summary>
    public bool IsPersonal { get; set; }

    /// <summary>Disposition du clavier de cet exemplaire : AZERTY, QWERTY, QWERTZ. Vide sans clavier.</summary>
    public string? KeyboardLayout { get; set; }

    /// <summary>Carte graphique ajoutée à cet exemplaire. La puce d'origine et l'écran sont dans l'affichage du modèle.</summary>
    public string? GraphicsCard { get; set; }

    /// <summary>Système d'exploitation installé sur cet exemplaire : « MS-DOS 6.22 », « Workbench 1.3 ».</summary>
    public Guid? OperatingSystemId { get; set; }

    public OperatingSystemName? OperatingSystem { get; set; }

    /// <summary>Type de pile ou de batterie de cet exemplaire : « CR2032 », « 4 × LR6 (AA) ». Il peut changer après une réparation.</summary>
    public string? Battery { get; set; }

    /// <summary>Nombre de piles à mettre dans l'appareil.</summary>
    public int? BatteryCount { get; set; }

    /// <summary>Le chargeur ou l'alimentation est dans la collection. Ses autres champs restent utiles pour en chercher un.</summary>
    public bool HasSupply { get; set; }

    /// <summary>Tension du chargeur ou de l'alimentation : « 9 V alternatif (CA) ».</summary>
    public string? SupplyVoltage { get; set; }

    /// <summary>Prise du chargeur ou de l'alimentation, du côté de l'appareil.</summary>
    public string? SupplyConnector { get; set; }

    /// <summary>Référence du chargeur ou de l'alimentation.</summary>
    public string? SupplyReference { get; set; }

    /// <summary>Référence du fabricant ou de l'éditeur, écrite sur l'objet ou sa boîte. Elle change parfois d'un exemplaire à l'autre.</summary>
    public string? Reference { get; set; }

    /// <summary>Support de cet exemplaire : cassette, disquette, cartouche. Vide pour un appareil.</summary>
    public Guid? MediumId { get; set; }

    public SoftwareMedium? Medium { get; set; }

    /// <summary>Nombre de supports, par exemple 2 pour un jeu sur deux disquettes.</summary>
    public int? MediumCount { get; set; }

    /// <summary>Format et capacité, propres à chaque machine : « Amiga double densité, 880 Ko ».</summary>
    public string? MediumFormat { get; set; }

    /// <summary>La cartouche MSX contient une puce sonore SCC de Konami.</summary>
    public bool HasSccChip { get; set; }

    /// <summary>La cartouche MSX est une MegaROM : une ROM de grande capacité, lue par pages.</summary>
    public bool IsMegaRom { get; set; }

    /// <summary>Version du logiciel. Vide pour un appareil.</summary>
    public string? SoftwareVersion { get; set; }

    /// <summary>Langue du logiciel et de son manuel. Vide pour un appareil.</summary>
    public string? SoftwareLanguage { get; set; }

    /// <summary>Le logiciel est une copie originale de l'éditeur, pas une duplication. Vide si ce n'est pas précisé, ou pour un autre objet qu'un logiciel.</summary>
    public bool? IsOriginalCopy { get; set; }

    /// <summary>Papier ou numérique. Vide si ce n'est pas précisé, ou pour un autre objet qu'un ouvrage.</summary>
    public WorkFormat? WorkFormat { get; set; }

    /// <summary>L'ouvrage a toutes ses pages. Vide si ce n'est pas précisé.</summary>
    public bool? IsComplete { get; set; }

    /// <summary>Ce qui manque à un ouvrage incomplet.</summary>
    [PersonalData(PersonalData.FreeTexts)]
    public string? MissingParts { get; set; }

    /// <summary>Langues d'un ouvrage, séparées par une virgule.</summary>
    public string? Languages { get; set; }

    [PersonalData(PersonalData.SerialNumbers)]
    public string? SerialNumber { get; set; }

    public WorkingState Working { get; set; }

    /// <summary>Avis du propriétaire sur la rareté de cet exemplaire. Une édition ou une boîte complète peut être plus rare que le modèle.</summary>
    public Rarity Rarity { get; set; }

    public Guid? ConditionId { get; set; }

    public Condition? Condition { get; set; }

    public bool HasOriginalBox { get; set; }

    /// <summary>Vide si la boîte d'origine est absente.</summary>
    public Guid? BoxConditionId { get; set; }

    public Condition? BoxCondition { get; set; }

    public bool HasOriginalManual { get; set; }

    /// <summary>Vide si le mode d'emploi d'origine est absent.</summary>
    public Guid? ManualConditionId { get; set; }

    public Condition? ManualCondition { get; set; }

    [PersonalData(PersonalData.FreeTexts)]
    public string? Modifications { get; set; }

    /// <summary>Personne à qui l'objet appartient.</summary>
    [PersonalData(PersonalData.People)]
    public string? Owner { get; set; }

    [PersonalData(PersonalData.ContactsAndPlaces)]
    public Guid? LocationId { get; set; }

    public Location? Location { get; set; }

    [PersonalData(PersonalData.Prices)]
    public decimal? PurchasePrice { get; set; }

    [PersonalData(PersonalData.Prices)]
    public string? PurchaseCurrency { get; set; }

    [PersonalData(PersonalData.Prices)]
    public DateOnly? PurchaseDate { get; set; }

    [PersonalData(PersonalData.People)]
    public string? Seller { get; set; }

    [PersonalData(PersonalData.FreeTexts)]
    public string? Notes { get; set; }

    /// <summary>Jour où la fiche a été saisie. L'utilisateur peut le corriger.</summary>
    public DateOnly? EnteredOn { get; set; }

    /// <summary>Jour de la dernière mise à jour, ou <see langword="null"/> si elle date d'avant ce champ.</summary>
    public DateOnly? UpdatedOn { get; set; }

    public List<Fault> Faults { get; init; } = [];

    public List<Upkeep> Upkeeps { get; init; } = [];

    public List<Loan> Loans { get; init; } = [];

    /// <summary>Vide tant que l'exemplaire fait partie de la collection.</summary>
    public Sale? Sale { get; set; }

    public List<StorageDevice> Storages { get; init; } = [];

    public List<Accessory> Accessories { get; init; } = [];

    public List<Estimate> Estimates { get; init; } = [];

    public List<Attachment> Attachments { get; init; } = [];
}

/// <summary>Disque ou lecteur monté dans cet exemplaire. Un ordinateur peut en avoir plusieurs, de types différents.</summary>
public sealed class StorageDevice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    /// <summary>Disque dur, SSD, lecteur de disquettes.</summary>
    public string? Type { get; init; }

    /// <summary>Ce qui le relie à l'appareil : IDE, SCSI, SATA.</summary>
    public string? Interface { get; init; }

    /// <summary>Capacité avec son unité : « 120 Go ».</summary>
    public string? Capacity { get; init; }
}

/// <summary>Accessoire fourni avec l'objet, ou qui manque : alimentation, câble, manuel.</summary>
public sealed class Accessory
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    public required string Name { get; init; }

    public int Quantity { get; init; } = 1;

    public bool IsPresent { get; init; } = true;

    public Guid? ConditionId { get; init; }

    public Condition? Condition { get; init; }

    /// <summary>À quoi il sert, par exemple « Image et son vers un téléviseur ».</summary>
    public string? Function { get; init; }

    /// <summary>Connecteurs, longueur, tension.</summary>
    public string? Characteristics { get; init; }

    /// <summary>Appareil avec lequel il est utilisé. Gardé par son nom, car il peut être absent de la collection.</summary>
    public string? UsedWith { get; init; }

    [PersonalData(PersonalData.FreeTexts)]
    public string? Note { get; init; }
}

/// <summary>Prix estimé, saisi par l'utilisateur. Les anciennes estimations forment l'historique.</summary>
[PersonalData(PersonalData.Prices)]
public sealed class Estimate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public required DateOnly Date { get; init; }

    public required decimal Low { get; init; }

    /// <summary>Haut de la fourchette. Vide pour un prix unique.</summary>
    public decimal? High { get; init; }

    public required string Currency { get; init; }

    public required string Country { get; init; }

    public string? Source { get; init; }

    public string? Note { get; init; }
}

public enum AttachmentKind
{
    Photo = 1,
    Document = 2,
}

/// <summary>Photo ou document. La base garde la référence, le module Fichiers garde le contenu.</summary>
[PersonalData(PersonalData.Files)]
public sealed class Attachment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    public required AttachmentKind Kind { get; init; }

    /// <summary>Nom d'origine, seulement pour l'affichage.</summary>
    public required string FileName { get; init; }

    /// <summary>Nom créé par l'application dans le dossier des fichiers.</summary>
    public required string StoredName { get; init; }

    public required long Size { get; init; }

    public bool IsMain { get; init; }

    public string? Caption { get; init; }
}
