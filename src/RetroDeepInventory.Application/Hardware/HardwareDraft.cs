using System.Text.Json.Serialization;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Fiche complète telle que l'utilisateur la saisit. Les listes liées sont données par leur nom.</summary>
public sealed record HardwareDraft
{
    public Guid? Id { get; init; }

    public required HardwareKind Kind { get; init; }

    /// <summary>Empreinte de la fiche à sa lecture. Elle évite d'effacer un changement fait entre-temps depuis un autre écran.</summary>
    [JsonIgnore]
    public string? Version { get; init; }

    public string? Name { get; init; }

    public string? Manufacturer { get; init; }

    public int? Year { get; init; }

    public string? Family { get; init; }

    public string? Category { get; init; }

    public string? PeripheralType { get; init; }

    public string? SoftwareType { get; init; }

    public string? SoftwareGenre { get; init; }

    /// <summary>Plate-forme d'un logiciel, par exemple MSX ou Amiga.</summary>
    public string? Platform { get; init; }

    public string? WorkType { get; init; }

    public string? Authors { get; init; }

    /// <summary>Édition d'un livre ou numéro d'un magazine.</summary>
    public string? Edition { get; init; }

    public int? PageCount { get; init; }

    public string? Dimensions { get; init; }

    /// <summary>
    /// Désigne le modèle : le fabricant et le nom, plus la plate-forme d'un logiciel, ou le type et l'édition d'un ouvrage. Deux fiches de même clé sont deux exemplaires.
    /// </summary>
    [JsonIgnore]
    public string ModelKey => $"{ReferenceEntry.Normalize(Manufacturer ?? string.Empty)}\n{ReferenceEntry.Normalize(Name ?? string.Empty)}"
        + Kind switch
        {
            HardwareKind.Software => $"\n{ReferenceEntry.Normalize(Platform ?? string.Empty)}",
            HardwareKind.Work => $"\n{ReferenceEntry.Normalize(WorkType ?? string.Empty)}\n{ReferenceEntry.Normalize(Edition ?? string.Empty)}",
            _ => string.Empty,
        };

    public string? Connector { get; init; }

    public string? Processor { get; init; }

    public string? Memory { get; init; }

    public string? Display { get; init; }

    public string? Sound { get; init; }

    public string? Ports { get; init; }

    public string? BuiltInLanguage { get; init; }

    public IReadOnlyList<SpecDraft> Specs { get; init; } = [];

    /// <summary>Familles et machines avec lesquelles un périphérique ou un logiciel fonctionne.</summary>
    public IReadOnlyList<CompatibilityDraft> Compatibilities { get; init; } = [];

    public string? KeyboardLayout { get; init; }

    public string? GraphicsCard { get; init; }

    public string? OperatingSystem { get; init; }

    public string? Battery { get; init; }

    public int? BatteryCount { get; init; }

    public bool HasSupply { get; init; }

    public string? SupplyVoltage { get; init; }

    public string? SupplyConnector { get; init; }

    public string? SupplyReference { get; init; }

    public string? Reference { get; init; }

    public string? Medium { get; init; }

    public int? MediumCount { get; init; }

    public string? MediumFormat { get; init; }

    public bool HasSccChip { get; init; }

    public bool IsMegaRom { get; init; }

    public string? SoftwareVersion { get; init; }

    public string? SoftwareLanguage { get; init; }

    /// <summary>Vide si ce n'est pas précisé.</summary>
    public bool? IsOriginalCopy { get; init; }

    public WorkFormat? WorkFormat { get; init; }

    /// <summary>Vide si ce n'est pas précisé.</summary>
    public bool? IsComplete { get; init; }

    public string? MissingParts { get; init; }

    /// <summary>Langues d'un ouvrage, séparées par une virgule.</summary>
    public string? Languages { get; init; }

    public string? SerialNumber { get; init; }

    public string? Owner { get; init; }

    public WorkingState Working { get; init; }

    public Rarity Rarity { get; init; }

    /// <summary>Toute la fiche est une donnée personnelle.</summary>
    public bool IsPersonal { get; init; }

    public Guid? ConditionId { get; init; }

    public bool HasOriginalBox { get; init; }

    public Guid? BoxConditionId { get; init; }

    public bool HasOriginalManual { get; init; }

    public Guid? ManualConditionId { get; init; }

    public string? Modifications { get; init; }

    public string? Location { get; init; }

    public decimal? PurchasePrice { get; init; }

    public string? PurchaseCurrency { get; init; }

    public DateOnly? PurchaseDate { get; init; }

    public string? Seller { get; init; }

    public string? Notes { get; init; }

    /// <summary>Sans valeur, le jour du premier enregistrement.</summary>
    public DateOnly? EnteredOn { get; init; }

    /// <summary>Sans changement, chaque enregistrement y met le jour même.</summary>
    public DateOnly? UpdatedOn { get; init; }

    public IReadOnlyList<FaultDraft> Faults { get; init; } = [];

    public IReadOnlyList<UpkeepDraft> Upkeeps { get; init; } = [];

    public IReadOnlyList<LoanDraft> Loans { get; init; } = [];

    public SaleDraft? Sale { get; init; }

    public IReadOnlyList<StorageDraft> Storages { get; init; } = [];

    public IReadOnlyList<AccessoryDraft> Accessories { get; init; } = [];

    public IReadOnlyList<EstimateDraft> Estimates { get; init; } = [];

    public IReadOnlyList<AttachmentDraft> Attachments { get; init; } = [];

    /// <summary>
    /// Nouvelle fiche pour un autre exemplaire. Ce qui n'appartient qu'au premier n'est pas repris : numéro de série, achat, pannes, entretiens, prêts, vente, photos et documents.
    /// </summary>
    public HardwareDraft Duplicate() => this with
    {
        Id = null,
        Version = null,
        SerialNumber = null,
        PurchasePrice = null,
        PurchaseCurrency = null,
        PurchaseDate = null,
        Seller = null,
        EnteredOn = null,
        UpdatedOn = null,
        Faults = [],
        Upkeeps = [],
        Loans = [],
        Sale = null,
        Attachments = [],
    };
}

public sealed record SpecDraft(string? Name, string? Value);

/// <param name="Family">Famille compatible.</param>
/// <param name="Machine">Modèle de machine, ou vide si toute la famille convient.</param>
/// <param name="Note">Précision, par exemple l'adaptateur nécessaire.</param>
/// <param name="OperatingSystem">Système d'exploitation nécessaire, pour un logiciel seulement.</param>
public sealed record CompatibilityDraft(string? Family, string? Machine, string? Note, string? OperatingSystem = null);

/// <param name="Date">Date du constat.</param>
/// <param name="Problem">Ce qui est constaté.</param>
/// <param name="Attempts">Ce qui a déjà été vérifié ou essayé.</param>
/// <param name="Solution">Ce qui a réparé la panne.</param>
/// <param name="IsResolved">La panne est réparée.</param>
public sealed record FaultDraft(DateOnly Date, string? Problem, string? Attempts, string? Solution, bool IsResolved);

/// <param name="Task">Ce qui est à faire ou a été fait.</param>
/// <param name="PlannedOn">Date du rappel, ou vide si c'est à faire dès que possible.</param>
/// <param name="DoneOn">Vide tant que l'entretien reste à faire.</param>
public sealed record UpkeepDraft(string? Task, DateOnly? PlannedOn, DateOnly? DoneOn, string? Note);

/// <summary>Prêt ou autre sortie d'un exemplaire.</summary>
public sealed record LoanDraft
{
    public string? Borrower { get; init; }

    public string? Contact { get; init; }

    public string? Purpose { get; init; }

    public string? Place { get; init; }

    public DateOnly LentOn { get; init; }

    public DateOnly? DueOn { get; init; }

    public DateOnly? ReturnedOn { get; init; }

    public Guid? ConditionBeforeId { get; init; }

    public Guid? ConditionAfterId { get; init; }

    public string? Note { get; init; }
}

/// <param name="SoldOn">Date de la vente.</param>
/// <param name="Price">Prix reçu, vide pour un don.</param>
/// <param name="Fees">Coût de la vente : commission, envoi.</param>
/// <param name="Currency">Monnaie du prix et des frais.</param>
/// <param name="Buyer">Acheteur.</param>
/// <param name="Contact">Contact de l'acheteur.</param>
/// <param name="Note">Remarque.</param>
public sealed record SaleDraft(
    DateOnly SoldOn, decimal? Price, decimal? Fees, string? Currency, string? Buyer, string? Contact, string? Note);

/// <summary>Disque ou lecteur monté dans l'appareil. Un seul champ rempli suffit.</summary>
/// <param name="Type">Disque dur, SSD, lecteur de disquettes.</param>
/// <param name="Interface">IDE, SCSI, SATA.</param>
/// <param name="Capacity">Capacité avec son unité.</param>
public sealed record StorageDraft(string? Type, string? Interface, string? Capacity);

/// <summary>Accessoire fourni : souris, alimentation, câble.</summary>
/// <param name="Name">Nom.</param>
/// <param name="Quantity">Nombre.</param>
/// <param name="IsPresent">Faux s'il manque.</param>
/// <param name="ConditionId">État.</param>
/// <param name="Note">Remarque.</param>
/// <param name="Function">À quoi il sert.</param>
/// <param name="Characteristics">Connecteurs, longueur, tension.</param>
/// <param name="UsedWith">Appareil avec lequel il est utilisé.</param>
public sealed record AccessoryDraft(
    string? Name,
    int Quantity,
    bool IsPresent,
    Guid? ConditionId,
    string? Note,
    string? Function = null,
    string? Characteristics = null,
    string? UsedWith = null);

public sealed record EstimateDraft(
    DateOnly Date, decimal? Low, decimal? High, string? Currency, string? Country, string? Source, string? Note);

/// <param name="Id">Identifiant de la pièce jointe, nouveau si <paramref name="NewFile"/> est donné.</param>
/// <param name="Kind">Photo ou document.</param>
/// <param name="FileName">Nom d'origine.</param>
/// <param name="IsMain">Photo principale.</param>
/// <param name="Caption">Légende.</param>
/// <param name="NewFile">Fichier à copier, ou vide si la pièce est déjà enregistrée.</param>
public sealed record AttachmentDraft(
    Guid Id,
    AttachmentKind Kind,
    string FileName,
    bool IsMain,
    string? Caption,
    [property: JsonIgnore] AttachmentSource? NewFile = null);
