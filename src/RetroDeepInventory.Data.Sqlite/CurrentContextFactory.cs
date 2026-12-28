using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Ouvre la base de la collection actuelle, qui peut changer pendant l'utilisation.</summary>
internal sealed class CurrentContextFactory(ICollectionLocation location) : IDbContextFactory<InventoryDbContext>
{
    private readonly Lock _lock = new();
    private string? _path;
    private DbContextOptions<InventoryDbContext>? _options;

    public InventoryDbContext CreateDbContext()
    {
        lock (_lock)
        {
            var path = location.Current.Database;
            if (_options is null || path != _path)
            {
                // Libère l'ancienne base : Windows refuserait sinon de la déplacer.
                SqliteConnection.ClearAllPools();
                var connection = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true };
                _options = new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection.ToString()).Options;
                _path = path;
            }

            return new InventoryDbContext(_options);
        }
    }
}
