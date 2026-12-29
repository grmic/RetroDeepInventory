namespace RetroDeepInventory.Application.Accounts;

/// <summary>Droits d'un compte de l'accès web. Le client lourd n'a pas de compte.</summary>
public enum AccountRole
{
    /// <summary>Lecture seule.</summary>
    Consultation,

    /// <summary>Lecture et écriture, comptes et serveur.</summary>
    Administration,

    /// <summary>Lecture seule de la collection, et dialogue avec l'IA. Ses conversations n'entrent pas dans la base.</summary>
    ConsultationIa,
}

public enum AccountProblem
{
    InvalidName,
    DuplicateName,
    PasswordLength,
    PasswordTooCommon,

    /// <summary>Le nouveau mot de passe est identique à l'ancien.</summary>
    SamePassword,

    /// <summary>Il doit toujours rester un compte Administration actif.</summary>
    LastAdministrator,
    NotFound,
}

public sealed record Account
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required AccountRole Role { get; init; }

    public required string PasswordHash { get; init; }

    /// <summary>Un mot de passe provisoire doit être remplacé à la première connexion.</summary>
    public bool MustChangePassword { get; init; }

    public bool IsDisabled { get; init; }

    /// <summary>Un compte qui lit seulement ne voit pas les données personnelles, sauf accord.</summary>
    public bool ShowsPersonalData { get; init; }

    /// <summary>Change avec le mot de passe, le rôle ou l'état du compte : les connexions ouvertes sont alors fermées.</summary>
    public required Guid Stamp { get; init; }

    public int Failures { get; init; }

    public DateTime? BlockedUntil { get; init; }

    public bool IsAdministrator => Role == AccountRole.Administration;

    public bool TalksToAi => Role is AccountRole.Administration or AccountRole.ConsultationIa;

    public bool SeesPersonalData => IsAdministrator || ShowsPersonalData;
}

public enum SignInOutcome
{
    Success,

    /// <summary>Nom, mot de passe ou compte refusé. La raison n'est pas donnée à la personne.</summary>
    Refused,

    /// <summary>Trop d'échecs : même le bon mot de passe est refusé pendant l'attente.</summary>
    Blocked,
}

public sealed record SignInResult(SignInOutcome Outcome, Account? Account = null);

/// <summary>Comptes de l'accès web, dans une base séparée de la collection.</summary>
public interface IAccountService
{
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken = default);

    Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasAdministratorAsync(CancellationToken cancellationToken = default);

    /// <param name="name">Nom de connexion.</param>
    /// <param name="role">Droits.</param>
    /// <param name="password">Mot de passe choisi.</param>
    /// <param name="isTemporary">La personne devra le remplacer.</param>
    /// <param name="cancellationToken">Annulation.</param>
    /// <returns><see langword="null"/> si le compte est créé.</returns>
    Task<AccountProblem?> AddAsync(
        string? name, AccountRole role, string? password, bool isTemporary, CancellationToken cancellationToken = default);

    Task<AccountProblem?> SetPasswordAsync(Guid id, string? password, bool isTemporary, CancellationToken cancellationToken = default);

    Task<AccountProblem?> SetRoleAsync(Guid id, AccountRole role, CancellationToken cancellationToken = default);

    Task<AccountProblem?> SetDisabledAsync(Guid id, bool isDisabled, CancellationToken cancellationToken = default);

    Task<AccountProblem?> SetPersonalDataAsync(Guid id, bool isShown, CancellationToken cancellationToken = default);

    Task<AccountProblem?> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SignInResult> SignInAsync(string? name, string? password, CancellationToken cancellationToken = default);
}

/// <summary>Enregistrement des comptes. Implémenté par le module de données.</summary>
public interface IAccountStore
{
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Crée ou remplace un compte.</summary>
    Task SaveAsync(Account account, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Remplace tous les comptes en une fois, ou n'en change aucun.</summary>
    Task ReplaceAllAsync(IReadOnlyList<Account> accounts, CancellationToken cancellationToken);
}
