using RetroDeepInventory.Application.Localization;

namespace RetroDeepInventory.Application.Accounts;

/// <summary>Droits d'un rôle de l'accès web. Lire la collection est toujours permis. Les nombres sont enregistrés : ne jamais les changer.</summary>
[Flags]
public enum AccountRights
{
    None = 0,

    /// <summary>Créer et modifier des fiches et des photos.</summary>
    Edit = 1,
    Delete = 2,

    /// <summary>Remplir une fiche avec l'IA ou via Internet.</summary>
    Fill = 4,
    PersonalData = 8,
    Export = 16,
    SearchWithAi = 32,
    TalkToAi = 64,
}

/// <summary>Rôle d'un compte web, avec ses droits. Le rôle Administration a tous les droits et ne change jamais.</summary>
public sealed record AccountRole
{
    public static AccountRole Administration { get; } = new()
    {
        Id = new Guid("0190a000-0000-7000-8000-000000000001"),
        Rights = Enum.GetValues<AccountRights>().Aggregate((all, right) => all | right),
    };

    public static AccountRole Consultation { get; } = new()
    {
        Id = new Guid("0190a000-0000-7000-8000-000000000002"),
        Rights = AccountRights.Export | AccountRights.SearchWithAi,
    };

    public static AccountRole ConsultationIa { get; } = new()
    {
        Id = new Guid("0190a000-0000-7000-8000-000000000003"),
        Rights = AccountRights.Export | AccountRights.SearchWithAi | AccountRights.TalkToAi,
    };

    /// <summary>Rôles d'une installation neuve, du plus limité au plus étendu.</summary>
    public static IReadOnlyList<AccountRole> BuiltIn { get; } = [Consultation, ConsultationIa, Administration];

    /// <summary>Droits qui se choisissent.</summary>
    public static IReadOnlyList<AccountRights> Choices { get; } = [.. Enum.GetValues<AccountRights>().Where(right => right != AccountRights.None)];

    public required Guid Id { get; init; }

    /// <summary>Vide pour un rôle fourni qui n'a pas été renommé : son nom suit alors la langue.</summary>
    public string? Name { get; init; }

    public required AccountRights Rights { get; init; }

    /// <summary>Seul ce rôle gère les comptes et les rôles : un autre pourrait se donner tous les droits.</summary>
    public bool IsAdministration => Id == Administration.Id;

    public string Label => Name ?? Key switch
    {
        nameof(Administration) => "Administration",
        nameof(Consultation) => AppLanguage.IsEnglish ? "Read only" : "Consultation",
        nameof(ConsultationIa) => AppLanguage.IsEnglish ? "Reader and AI user" : "Lecteur et utilisateur IA",
        var id => id,
    };

    /// <summary>Désigne le rôle dans un fichier, une commande ou un formulaire.</summary>
    public string Key => Id == Administration.Id ? nameof(Administration)
        : Id == Consultation.Id ? nameof(Consultation)
        : Id == ConsultationIa.Id ? nameof(ConsultationIa)
        : Id.ToString();

    public bool Allows(AccountRights rights) => IsAdministration || (Rights & rights) == rights;

    /// <summary>Ajoute les droits nécessaires aux autres. La page de modification montre toute la fiche, donc les données personnelles.</summary>
    public static AccountRights Complete(AccountRights rights)
    {
        if ((rights & (AccountRights.Delete | AccountRights.Fill)) != 0)
        {
            rights |= AccountRights.Edit;
        }

        return (rights & AccountRights.Edit) != 0 ? rights | AccountRights.PersonalData : rights;
    }

    /// <summary>Retire un droit, et ceux qui en ont besoin.</summary>
    public static AccountRights Remove(AccountRights rights, AccountRights removed) => Choices
        .Where(right => (rights & right) != 0 && (Complete(right) & removed) == 0)
        .Aggregate(AccountRights.None, (kept, right) => kept | right);
}
