namespace RetroDeepInventory.Domain;

/// <summary>Groupes de données personnelles, que l'utilisateur peut retirer d'un export.</summary>
public enum PersonalData
{
    /// <summary>Vendeur, acheteur, emprunteur.</summary>
    People,

    /// <summary>Contacts, lieux et emplacements.</summary>
    ContactsAndPlaces,

    /// <summary>Prix payés, prix de vente, frais, estimations.</summary>
    Prices,

    SerialNumbers,

    /// <summary>Textes libres, qui peuvent citer une personne ou une adresse.</summary>
    FreeTexts,

    /// <summary>Photos et documents : factures, lieu de prise de vue.</summary>
    Files,

    /// <summary>Conversations avec l'IA, qui peuvent parler de tout ce qui précède.</summary>
    Conversations,

    /// <summary>Fiches que l'utilisateur a marquées comme personnelles : elles sont retirées en entier.</summary>
    Records,
}

/// <summary>
/// Classe une donnée enregistrée. À l'exclusion, une valeur facultative est effacée,
/// et une valeur obligatoire supprime sa ligne entière. Sur une classe, toutes ses lignes sont supprimées.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class)]
public sealed class PersonalDataAttribute(PersonalData group) : Attribute
{
    public PersonalData Group { get; } = group;
}
