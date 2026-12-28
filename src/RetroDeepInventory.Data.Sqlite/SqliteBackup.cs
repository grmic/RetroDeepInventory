using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Copie de la base gardée avant un changement important.</summary>
internal sealed class SqliteBackup(ICollectionLocation location)
{
    public async Task CreateAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        var paths = location.Current;
        Directory.CreateDirectory(paths.Backups);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var copy = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(paths.Backups, $"{Path.GetFileNameWithoutExtension(paths.Database)}.{stamp}.sauvegarde.db"),
            Pooling = false,
        };
        await using var destination = new SqliteConnection(copy.ToString());
        await destination.OpenAsync(cancellationToken);
        await context.Database.OpenConnectionAsync(cancellationToken);
        ((SqliteConnection)context.Database.GetDbConnection()).BackupDatabase(destination);
        await context.Database.CloseConnectionAsync();
    }
}
