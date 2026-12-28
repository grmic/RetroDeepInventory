namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Panne d'un exemplaire, gardée après la réparation comme historique.</summary>
[PersonalData(PersonalData.FreeTexts)]
public sealed class Fault
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    public DateOnly Date { get; init; }

    /// <summary>Ce qui est constaté : écran noir, voyant éteint, bruit.</summary>
    public required string Problem { get; init; }

    /// <summary>Ce qui a déjà été vérifié ou essayé.</summary>
    public string? Attempts { get; init; }

    public string? Solution { get; init; }

    public bool IsResolved { get; init; }
}
