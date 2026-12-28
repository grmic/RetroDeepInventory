using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteStorageInitializer(
    IDbContextFactory<InventoryDbContext> contexts, SqliteBackup backup, ICollectionLocation location) : IStorageInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        CreatePrivateDirectory(Path.GetDirectoryName(location.Current.Database)!);

        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await BackUpBeforeUpgradeAsync(context, cancellationToken);
        UpgradeFunctions.AddTo(context);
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

        // Une ancienne base a déjà les types saisis dans ses fiches.
        var knownTypes = await context.PeripheralTypes.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        await AddOnceAsync(context, Setting.StarterPeripheralTypesAdded, () =>
            context.PeripheralTypes.AddRange(StarterLists.PeripheralTypes.Select(name => new PeripheralType(name))
                .Where(entry => !knownTypes.Contains(entry.NormalizedName))),
            cancellationToken);
    }

    /// <summary>Garde une copie de la base avant de changer sa structure.</summary>
    private async Task BackUpBeforeUpgradeAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        if (!File.Exists(location.Current.Database)
            || !(await context.Database.GetAppliedMigrationsAsync(cancellationToken)).Any()
            || !(await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        {
            return;
        }

        await backup.CreateAsync(context, cancellationToken);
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
