using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Accounts;

internal sealed partial class AccountService(IAccountStore store, TimeProvider clock, IAuditLog audit) : IAccountService, IDisposable
{
    private const int FreeAttempts = 5;
    private const int MaxDelayMinutes = 60;

    // Une modification lit puis écrit : deux demandes en même temps ne doivent pas retirer les deux derniers administrateurs.
    private readonly SemaphoreSlim _single = new(1);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public void Dispose() => _single.Dispose();

    public Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) => store.ListAsync(cancellationToken);

    public async Task<Account?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await store.ListAsync(cancellationToken)).FirstOrDefault(account => account.Id == id);

    public async Task<bool> HasAdministratorAsync(CancellationToken cancellationToken) =>
        (await store.ListAsync(cancellationToken)).Any(IsActiveAdministrator);

    public async Task<AccountProblem?> AddAsync(
        string? name, AccountRole role, string? password, bool isTemporary, CancellationToken cancellationToken)
    {
        if (!ReferenceEntry.IsValidName(name))
        {
            return AccountProblem.InvalidName;
        }

        if (PasswordRules.Check(password, name!) is { } problem)
        {
            return problem;
        }

        var hash = await Task.Run(() => PasswordHash.Create(password!), cancellationToken);
        return await RunAsync(
            async accounts =>
            {
                if (accounts.Any(account => HasName(account, name!)))
                {
                    return AccountProblem.DuplicateName;
                }

                if (await FindRoleAsync(role, cancellationToken) is not { } known)
                {
                    return AccountProblem.RoleNotFound;
                }

                await store.SaveAsync(
                    new Account
                    {
                        Id = Guid.CreateVersion7(),
                        Name = name!.Trim(),
                        Role = known,
                        PasswordHash = hash,
                        MustChangePassword = isTemporary,
                        Stamp = Guid.NewGuid(),
                    },
                    cancellationToken);
                audit.Write(AuditAction.AccountAdded, name.Trim(), known.Label);
                return null;
            },
            cancellationToken);
    }

    public async Task<AccountProblem?> SetPasswordAsync(Guid id, string? password, bool isTemporary, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken) is not { } known)
        {
            return AccountProblem.NotFound;
        }

        if (PasswordRules.Check(password, known.Name) is { } problem)
        {
            return problem;
        }

        if (await Task.Run(() => PasswordHash.Verify(known.PasswordHash, password!), cancellationToken))
        {
            return AccountProblem.SamePassword;
        }

        var hash = await Task.Run(() => PasswordHash.Create(password!), cancellationToken);
        return await ChangeAsync(
            id,
            account => account with
            {
                PasswordHash = hash,
                MustChangePassword = isTemporary,
                Failures = 0,
                BlockedUntil = null,
                Stamp = Guid.NewGuid(),
            },
            AuditAction.PasswordChanged,
            null,
            cancellationToken);
    }

    public async Task<AccountProblem?> SetRoleAsync(Guid id, AccountRole role, CancellationToken cancellationToken) =>
        await FindRoleAsync(role, cancellationToken) is { } known
            ? await ChangeAsync(id, account => account with { Role = known, Stamp = Guid.NewGuid() }, AuditAction.AccountRoleChanged, known.Label, cancellationToken)
            : AccountProblem.RoleNotFound;

    public Task<AccountProblem?> SetDisabledAsync(Guid id, bool isDisabled, CancellationToken cancellationToken) =>
        ChangeAsync(
            id,
            account => account with { IsDisabled = isDisabled, Failures = 0, BlockedUntil = null, Stamp = Guid.NewGuid() },
            isDisabled ? AuditAction.AccountDisabled : AuditAction.AccountEnabled,
            null,
            cancellationToken);

    public Task<AccountProblem?> SetPersonalDataAsync(Guid id, bool isShown, CancellationToken cancellationToken) =>
        ChangeAsync(id, account => account with { ShowsPersonalData = isShown }, isShown ? AuditAction.PersonalDataShown : AuditAction.PersonalDataHidden, null, cancellationToken);

    public Task<AccountProblem?> DeleteAsync(Guid id, CancellationToken cancellationToken) => RunAsync(
        async accounts =>
        {
            if (accounts.FirstOrDefault(account => account.Id == id) is not { } removed)
            {
                return AccountProblem.NotFound;
            }

            if (IsActiveAdministrator(removed) && accounts.Count(IsActiveAdministrator) == 1)
            {
                return AccountProblem.LastAdministrator;
            }

            await store.DeleteAsync(id, cancellationToken);
            audit.Write(AuditAction.AccountDeleted, removed.Name);
            return null;
        },
        cancellationToken);

    public async Task<SignInResult> SignInAsync(string? name, string? password, CancellationToken cancellationToken)
    {
        // Un très long texte ferait travailler le serveur pour rien.
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(password) || password.Length > PasswordRules.MaxLength)
        {
            return new SignInResult(SignInOutcome.Refused);
        }

        var known = (await store.ListAsync(cancellationToken)).FirstOrDefault(account => HasName(account, name));
        if (known?.BlockedUntil > Now)
        {
            audit.Write(AuditAction.SignInRefused, known.Name, "Blocked");
            return new SignInResult(SignInOutcome.Blocked);
        }

        var isRight = await Task.Run(() => PasswordHash.Verify(known?.PasswordHash, password), cancellationToken);
        if (known is null)
        {
            // Le nom saisi n'est pas noté : certains y tapent leur mot de passe par erreur.
            audit.Write(AuditAction.SignInRefused);
            return new SignInResult(SignInOutcome.Refused);
        }

        if (!isRight)
        {
            audit.Write(AuditAction.SignInRefused, known.Name);
            await RunAsync(
                async accounts =>
                {
                    if (accounts.FirstOrDefault(account => account.Id == known.Id) is { } current)
                    {
                        var failures = current.Failures + 1;
                        await store.SaveAsync(current with { Failures = failures, BlockedUntil = DelayAfter(failures) }, cancellationToken);
                    }

                    return null;
                },
                cancellationToken);
            return new SignInResult(SignInOutcome.Refused);
        }

        if (known.IsDisabled)
        {
            audit.Write(AuditAction.SignInRefused, known.Name, "Disabled");
            return new SignInResult(SignInOutcome.Refused);
        }

        var renewed = PasswordHash.IsOutdated(known.PasswordHash)
            ? await Task.Run(() => PasswordHash.Create(password), cancellationToken)
            : known.PasswordHash;
        if (known.Failures > 0 || renewed != known.PasswordHash)
        {
            await ChangeAsync(
                known.Id,
                account => account with
                {
                    Failures = 0,
                    BlockedUntil = null,
                    PasswordHash = account.PasswordHash == known.PasswordHash ? renewed : account.PasswordHash,
                },
                null,
                null,
                cancellationToken);
        }

        return new SignInResult(SignInOutcome.Success, known);
    }

    /// <summary>Attente de 1, 2, 4… minutes à partir du cinquième échec, une heure au plus.</summary>
    private DateTime? DelayAfter(int failures) => failures < FreeAttempts
        ? null
        : Now.AddMinutes(Math.Min(MaxDelayMinutes, Math.Pow(2, Math.Min(failures - FreeAttempts, 10))));

    private static bool IsActiveAdministrator(Account account) => account is { IsAdministrator: true, IsDisabled: false };

    private static bool HasName(Account account, string name) =>
        ReferenceEntry.Normalize(account.Name) == ReferenceEntry.Normalize(name);

    private Task<AccountProblem?> ChangeAsync(
        Guid id, Func<Account, Account> change, AuditAction? action, string? detail, CancellationToken cancellationToken) => RunAsync(
        async accounts =>
        {
            if (accounts.FirstOrDefault(account => account.Id == id) is not { } current)
            {
                return AccountProblem.NotFound;
            }

            var changed = change(current);
            if (IsActiveAdministrator(current) && !IsActiveAdministrator(changed) && accounts.Count(IsActiveAdministrator) == 1)
            {
                return AccountProblem.LastAdministrator;
            }

            await store.SaveAsync(changed, cancellationToken);
            if (action is { } done)
            {
                audit.Write(done, current.Name, detail);
            }

            return null;
        },
        cancellationToken);

    private async Task<AccountProblem?> RunAsync(
        Func<IReadOnlyList<Account>, Task<AccountProblem?>> change, CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            return await change(await store.ListAsync(cancellationToken));
        }
        finally
        {
            _single.Release();
        }
    }
}
