using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteReferenceListStore<T>(IDbContextFactory<InventoryDbContext> contexts) : IReferenceListStore<T>
    where T : ReferenceEntry
{
    // SQLITE_CONSTRAINT_UNIQUE, https://www.sqlite.org/rescode.html#constraint_unique
    private const int UniqueConstraintViolation = 2067;

    public async Task<IReadOnlyList<T>> ListAsync(CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Set<T>().AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<T?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Set<T>().AsNoTracking().SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);
    }

    public async Task<bool> TryAddAsync(T entry, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        context.Add(entry);
        return await TrySaveAsync(context, cancellationToken);
    }

    public async Task<bool> TryUpdateAsync(T entry, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        context.Update(entry);
        return await TrySaveAsync(context, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Set<T>().Where(entry => entry.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
    }

    private static async Task<bool> TrySaveAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: UniqueConstraintViolation })
        {
            return false;
        }
    }
}
