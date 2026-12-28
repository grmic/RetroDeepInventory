namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Vente d'un exemplaire. Sa fiche est gardée pour l'historique.</summary>
public sealed class Sale
{
    public Guid ItemId { get; set; }

    public DateOnly SoldOn { get; init; }

    /// <summary>Prix reçu. Vide pour un don.</summary>
    [PersonalData(PersonalData.Prices)]
    public decimal? Price { get; init; }

    /// <summary>Coût de la vente : commission, envoi, emballage.</summary>
    [PersonalData(PersonalData.Prices)]
    public decimal? Fees { get; init; }

    [PersonalData(PersonalData.Prices)]
    public string? Currency { get; init; }

    [PersonalData(PersonalData.People)]
    public string? Buyer { get; init; }

    [PersonalData(PersonalData.ContactsAndPlaces)]
    public string? Contact { get; init; }

    [PersonalData(PersonalData.FreeTexts)]
    public string? Note { get; init; }
}
