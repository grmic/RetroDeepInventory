using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteStorageInitializer(
    IDbContextFactory<InventoryDbContext> contexts, SqliteBackup backup, ICollectionLocation location) : IStorageInitializer
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        PrivateDirectory.Create(Path.GetDirectoryName(location.Current.Database)!);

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
        await AddLaterListsAsync(context, cancellationToken);

        var knownManufacturers = await context.Manufacturers.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        await AddOnceAsync(context, Setting.StarterManufacturersAdded, () =>
            context.Manufacturers.AddRange(StarterLists.Manufacturers.Select(name => new Manufacturer(name))
                .Where(entry => !knownManufacturers.Contains(entry.NormalizedName))),
            cancellationToken);

        var knownSystems = await context.OperatingSystems.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        await AddOnceAsync(context, Setting.StarterOperatingSystemsAdded, () =>
            context.OperatingSystems.AddRange(StarterLists.OperatingSystems.Select(name => new OperatingSystemName(name))
                .Where(entry => !knownSystems.Contains(entry.NormalizedName))),
            cancellationToken);
    }

    /// <summary>Une base commencée dans une langue reçoit ces listes dans la même langue, même si l'interface en a changé.</summary>
    private static async Task AddLaterListsAsync(InventoryDbContext context, CancellationToken cancellationToken)
    {
        var categories = await context.Categories.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        var knownTypes = await context.SoftwareTypes.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        int Shared(string language) => AppLanguage.In(language, () => StarterLists.Categories)
            .Count(name => categories.Contains(ReferenceEntry.Normalize(name)));
        var (french, english) = (Shared(AppLanguage.French), Shared(AppLanguage.English));
        var language = french == english
            ? AppLanguage.IsEnglish ? AppLanguage.English : AppLanguage.French
            : french > english ? AppLanguage.French : AppLanguage.English;
        await AddOnceAsync(context, Setting.StarterSoftwareListsAdded, () =>
        {
            context.SoftwareTypes.AddRange(AppLanguage.In(language, () => StarterLists.SoftwareTypes).Select(name => new SoftwareType(name))
                .Where(entry => !knownTypes.Contains(entry.NormalizedName)));
            context.SoftwareGenres.AddRange(AppLanguage.In(language, () => StarterLists.SoftwareGenres).Select(name => new SoftwareGenre(name)));
        }, cancellationToken);

        var knownPlatforms = await context.Platforms.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        var knownMedia = await context.SoftwareMedia.Select(entry => entry.NormalizedName).ToListAsync(cancellationToken);
        await AddOnceAsync(context, Setting.StarterPlatformsAndMediaAdded, () =>
        {
            context.Platforms.AddRange(AppLanguage.In(language, () => StarterLists.Platforms).Select(name => new Platform(name))
                .Where(entry => !knownPlatforms.Contains(entry.NormalizedName)));
            context.SoftwareMedia.AddRange(AppLanguage.In(language, () => StarterLists.Media).Select(name => new SoftwareMedium(name))
                .Where(entry => !knownMedia.Contains(entry.NormalizedName)));
        }, cancellationToken);

        await AddOnceAsync(context, Setting.StarterWorkTypesAdded, () =>
            context.WorkTypes.AddRange(AppLanguage.In(language, () => StarterLists.WorkTypes).Select(name => new WorkType(name))),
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
}
