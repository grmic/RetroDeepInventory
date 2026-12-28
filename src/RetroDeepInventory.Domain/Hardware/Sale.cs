namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Vente d'un exemplaire. Sa fiche est gardée pour l'historique.</summary>
public sealed class Sale
{
    public Guid ItemId { get; set; }

    public DateOnly SoldOn { get; init; }

    /// <summary>Prix reçu. Vide pour un don.</summary>
    public decimal? Price { get; init; }

    /// <summary>Coût de la vente : commission, envoi, emballage.</summary>
    public decimal? Fees { get; init; }

    public string? Currency { get; init; }

    public string? Buyer { get; init; }

    public string? Contact { get; init; }

    public string? Note { get; init; }
}
