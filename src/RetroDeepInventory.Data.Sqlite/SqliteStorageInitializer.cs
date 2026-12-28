using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteStorageInitializer(IDbContextFactory<InventoryDbContext> contexts, string databasePath) : IStorageInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        CreatePrivateDirectory(Path.GetDirectoryName(databasePath)!);

        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await BackUpBeforeUpgradeAsync(context, cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);

        // Chaque repère évite de recréer des entrées que l'utilisateur a supprimées.
        await AddOnceAsync(context, Setting.StarterListsAdded, () =>
        {
            context.Families.AddRange(StarterLists.Families.Select(name => new Family(name)));
            context.Categories.AddRange(StarterLists.Categories.Select(name => new Category(name)));
        }, cancellationToken);
        await AddOnceAsync(context, Setting.StarterConditionsAdded, () =>
            context.Conditions.AddRange(StarterLists.Conditions.Select((name, index) => new Condition(name) { Rank = index })),
            cancellationToken);
    }

    /// <summary>Garde une copie de la base avant de changer sa structure.</summary>
    private async Task BackUpBeforeUpgradeAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        if (!File.Exists(databasePath)
            || !(await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any()
            || !(await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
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

    private static async Task AddOnceAsync(
        InventoryDbContext context, string marker, Action addEntries, CancellationToken cancellationToken)
    {
        if (await context.Settings.AnyAsync(setting => setting.Key == marker, cancellationToken))
        {
            return;
        }

        addEntries();
        context.Settings.Add(new Setting { Key = marker, Value = "1" });
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Sous macOS et Linux, seul l'utilisateur peut lire le dossier. Windows protège déjà son profil.</summary>
    private static void CreatePrivateDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
