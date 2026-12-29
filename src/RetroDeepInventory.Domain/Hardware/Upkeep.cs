namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Entretien d'un exemplaire, à faire ou déjà fait : pile à retirer, condensateurs à remplacer.</summary>
[PersonalData(PersonalData.FreeTexts)]
public sealed class Upkeep
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    public required string Task { get; init; }

    /// <summary>Vide si l'entretien est à faire dès que possible.</summary>
    public DateOnly? PlannedOn { get; init; }

    /// <summary>Vide tant que l'entretien reste à faire.</summary>
    public DateOnly? DoneOn { get; init; }

    public string? Note { get; init; }

    public bool IsDue(DateOnly day) => DoneOn is null && !(PlannedOn > day);
}
