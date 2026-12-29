using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite.Accounts;

/// <summary>La base est créée à la première utilisation : qui n'utilise pas le serveur n'a pas de fichier de comptes.</summary>
internal sealed class SqliteAccountStore(ServerFolder folder) : IAccountStore, IDisposable
{
    private readonly SemaphoreSlim _creation = new(1);
    private bool _isReady;

    public void Dispose() => _creation.Dispose();

    public async Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(folder.Accounts))
        {
            return [];
        }

        await using var context = await OpenAsync(cancellationToken);
        var roles = (await ReadRolesAsync(context, cancellationToken)).ToDictionary(role => role.Id);
        var rows = await context.Accounts.AsNoTracking().OrderBy(row => EF.Property<string>(row, AccountDbContext.NormalizedName))
            .Select(row => new { Account = row, RoleId = EF.Property<Guid>(row, AccountDbContext.RoleId) }).ToListAsync(cancellationToken);
        return [.. rows.Select(row => row.Account with { Role = roles[row.RoleId] })];
    }

    public async Task SaveAsync(Account account, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        var entry = await context.Accounts.AnyAsync(row => row.Id == account.Id, cancellationToken)
            ? context.Update(account)
            : context.Add(account);
        Complete(entry);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        await context.Accounts.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task ReplaceAllAsync(IReadOnlyList<Account> accounts, IReadOnlyList<AccountRole> roles, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Accounts.ExecuteDeleteAsync(cancellationToken);
        await context.Roles.ExecuteDeleteAsync(cancellationToken);
        context.AddRange(roles);
        foreach (var account in accounts)
        {
            Complete(context.Add(account));
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AccountRole>> ListRolesAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(folder.Accounts))
        {
            return AccountRole.BuiltIn;
        }

        await using var context = await OpenAsync(cancellationToken);
        return await ReadRolesAsync(context, cancellationToken);
    }

    public async Task SaveRoleAsync(AccountRole role, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        context.Entry(role).State = await context.Roles.AnyAsync(row => row.Id == role.Id, cancellationToken) ? EntityState.Modified : EntityState.Added;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteRoleAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        await context.Roles.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Les droits d'Administration viennent du code : un droit ajouté plus tard lui revient aussi.</summary>
    private static async Task<List<AccountRole>> ReadRolesAsync(AccountDbContext context, CancellationToken cancellationToken) =>
        [.. (await context.Roles.AsNoTracking().ToListAsync(cancellationToken))
            .Select(role => role.IsAdministration ? AccountRole.Administration : role)];

    private static void Complete(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Account> entry)
    {
        entry.Property(AccountDbContext.NormalizedName).CurrentValue = ReferenceEntry.Normalize(entry.Entity.Name);
        entry.Property(AccountDbContext.RoleId).CurrentValue = entry.Entity.Role.Id;
    }

    private async Task<AccountDbContext> OpenAsync(CancellationToken cancellationToken)
    {
        await _creation.WaitAsync(cancellationToken);
        try
        {
            if (!_isReady || !File.Exists(folder.Accounts))
            {
                PrivateDirectory.Create(folder.Path);
                await using var context = AccountDbContext.Open(folder.Accounts);
                await context.Database.MigrateAsync(cancellationToken);
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(folder.Accounts, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                _isReady = true;
            }
        }
        finally
        {
            _creation.Release();
        }

        return AccountDbContext.Open(folder.Accounts);
    }
}
