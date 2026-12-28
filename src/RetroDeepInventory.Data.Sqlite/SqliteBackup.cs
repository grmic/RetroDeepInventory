using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Copie de la base gardée à côté d'elle avant un changement important.</summary>
internal sealed class SqliteBackup(string databasePath)
{
    public async Task CreateAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var copy = new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(databasePath, $".{stamp}.sauvegarde.db"),
            Pooling = false,
        };
        await using var destination = new SqliteConnection(copy.ToString());
        await destination.OpenAsync(cancellationToken);
        await context.Database.OpenConnectionAsync(cancellationToken);
        ((SqliteConnection)context.Database.GetDbConnection()).BackupDatabase(destination);
        await context.Database.CloseConnectionAsync();
    }
}
