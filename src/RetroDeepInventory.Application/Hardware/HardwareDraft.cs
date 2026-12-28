using System.Text.Json.Serialization;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Fiche complète telle que l'utilisateur la saisit. Les listes liées sont données par leur nom.</summary>
public sealed record HardwareDraft
{
    public Guid? Id { get; init; }

    public required HardwareKind Kind { get; init; }

    public string? Name { get; init; }

    public string? Manufacturer { get; init; }

    public int? Year { get; init; }

    public string? Family { get; init; }

    public string? Category { get; init; }

    public string? PeripheralType { get; init; }

    public string? Processor { get; init; }

    public string? Memory { get; init; }

    public string? Display { get; init; }

    public string? Sound { get; init; }

    public string? Ports { get; init; }

    public string? BuiltInLanguage { get; init; }

    public IReadOnlyList<SpecDraft> Specs { get; init; } = [];

    public string? SerialNumber { get; init; }

    public WorkingState Working { get; init; }

    public Guid? ConditionId { get; init; }

    public bool HasOriginalBox { get; init; }

    public Guid? BoxConditionId { get; init; }

    public string? Modifications { get; init; }

    public string? Location { get; init; }

    public decimal? PurchasePrice { get; init; }

    public string? PurchaseCurrency { get; init; }

    public DateOnly? PurchaseDate { get; init; }

    public string? Seller { get; init; }

    public string? Notes { get; init; }

    public IReadOnlyList<AccessoryDraft> Accessories { get; init; } = [];

    public IReadOnlyList<EstimateDraft> Estimates { get; init; } = [];

    public IReadOnlyList<AttachmentDraft> Attachments { get; init; } = [];
}

public sealed record SpecDraft(string? Name, string? Value);

public sealed record AccessoryDraft(string? Name, int Quantity, bool IsPresent, Guid? ConditionId, string? Note);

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
