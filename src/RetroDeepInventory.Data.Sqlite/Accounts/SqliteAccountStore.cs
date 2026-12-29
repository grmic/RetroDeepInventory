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
        return await context.Accounts.AsNoTracking().OrderBy(row => EF.Property<string>(row, AccountDbContext.NormalizedName)).ToListAsync(cancellationToken);
    }

    public async Task SaveAsync(Account account, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        var entry = await context.Accounts.AnyAsync(row => row.Id == account.Id, cancellationToken)
            ? context.Update(account)
            : context.Add(account);
        entry.Property(AccountDbContext.NormalizedName).CurrentValue = ReferenceEntry.Normalize(account.Name);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        await context.Accounts.Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task ReplaceAllAsync(IReadOnlyList<Account> accounts, CancellationToken cancellationToken)
    {
        await using var context = await OpenAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Accounts.ExecuteDeleteAsync(cancellationToken);
        foreach (var account in accounts)
        {
            context.Add(account).Property(AccountDbContext.NormalizedName).CurrentValue = ReferenceEntry.Normalize(account.Name);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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
