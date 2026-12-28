namespace RetroDeepInventory.Domain.Hardware;

/// <summary>Sortie d'un exemplaire : prêt, exposition, réparation à l'extérieur. Gardée après le retour.</summary>
public sealed class Loan
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid ItemId { get; set; }

    public int Order { get; set; }

    /// <summary>Personne ou organisme qui reçoit l'appareil.</summary>
    [PersonalData(PersonalData.People)]
    public required string Borrower { get; init; }

    /// <summary>Téléphone ou adresse, pour demander le retour.</summary>
    [PersonalData(PersonalData.ContactsAndPlaces)]
    public string? Contact { get; init; }

    /// <summary>Pourquoi, par exemple le nom d'une exposition.</summary>
    [PersonalData(PersonalData.FreeTexts)]
    public string? Purpose { get; init; }

    [PersonalData(PersonalData.ContactsAndPlaces)]
    public string? Place { get; init; }

    public DateOnly LentOn { get; init; }

    public DateOnly? DueOn { get; init; }

    /// <summary>Vide tant que l'appareil n'est pas revenu.</summary>
    public DateOnly? ReturnedOn { get; init; }

    public Guid? ConditionBeforeId { get; init; }

    public Condition? ConditionBefore { get; init; }

    public Guid? ConditionAfterId { get; init; }

    public Condition? ConditionAfter { get; init; }

    /// <summary>Accessoires prêtés, défauts constatés.</summary>
    [PersonalData(PersonalData.FreeTexts)]
    public string? Note { get; init; }
}
