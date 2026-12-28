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
        await context.Database.MigrateAsync(cancellationToken);

        // Le repère évite de recréer des entrées que l'utilisateur a supprimées.
        if (await context.Settings.AnyAsync(setting => setting.Key == Setting.StarterListsAdded, cancellationToken))
        {
            return;
        }

        context.Families.AddRange(StarterLists.Families.Select(name => new Family(name)));
        context.Categories.AddRange(StarterLists.Categories.Select(name => new Category(name)));
        context.Settings.Add(new Setting { Key = Setting.StarterListsAdded, Value = "1" });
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
