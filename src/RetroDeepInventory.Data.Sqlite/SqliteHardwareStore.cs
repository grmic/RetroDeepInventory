using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteHardwareStore(IDbContextFactory<InventoryDbContext> contexts) : IHardwareStore
{
    public async Task<IReadOnlyList<HardwareItem>> ListAsync(HardwareKind kind, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.CompleteItems()
            .Where(item => item.Model!.Kind == kind)
            .Include(item => item.Condition)
            .ToListAsync(cancellationToken);
    }

    public async Task<HardwareItem?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.CompleteItems()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<HardwareModel>> ListModelsAsync(HardwareKind kind, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareModels.AsNoTracking().AsSplitQuery()
            .Where(model => model.Kind == kind)
            .Include(model => model.Manufacturer)
            .Include(model => model.Family)
            .Include(model => model.Category)
            .Include(model => model.PeripheralType)
            .Include(model => model.SoftwareType)
            .Include(model => model.SoftwareGenre)
            .Include(model => model.Platform)
            .Include(model => model.WorkType)
            .Include(model => model.Specs)
            .Include(model => model.Compatibilities).ThenInclude(row => row.Family)
            .Include(model => model.Compatibilities).ThenInclude(row => row.OperatingSystem)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CountItemsAsync(Guid modelId, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareItems.CountAsync(item => item.ModelId == modelId, cancellationToken);
    }

    public async Task SaveAsync(HardwareModel model, HardwareItem item, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // Les lignes liées sont remplacées en bloc : la fiche saisie est toujours complète.
        await context.Set<ModelSpec>().Where(row => row.ModelId == model.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Compatibility>().Where(row => row.ModelId == model.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Loan>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Sale>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Fault>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Upkeep>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<StorageDevice>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Accessory>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Estimate>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Attachment>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);

        var oldName = await context.HardwareModels.Where(row => row.Id == model.Id)
            .Select(row => row.Name).SingleOrDefaultAsync(cancellationToken);
        if (oldName is not null && oldName != model.Name && model.Kind == HardwareKind.Machine)
        {
            await RenameInCompatibilitiesAsync(context, oldName, model.Name, cancellationToken);
        }

        var itemExists = await context.HardwareItems.AnyAsync(row => row.Id == item.Id, cancellationToken);
        context.Entry(model).State = oldName is not null ? EntityState.Modified : EntityState.Added;
        context.Entry(item).State = itemExists ? EntityState.Modified : EntityState.Added;
        context.AddRange(model.Specs);
        context.AddRange(model.Compatibilities);
        context.AddRange(item.Faults);
        context.AddRange(item.Upkeeps);
        context.AddRange(item.Loans);
        if (item.Sale is not null)
        {
            context.Add(item.Sale);
        }

        context.AddRange(item.Storages);
        context.AddRange(item.Accessories);
        context.AddRange(item.Estimates);
        context.AddRange(item.Attachments);

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Corriger le nom d'une machine garde ses périphériques et logiciels compatibles.</summary>
    private static Task<int> RenameInCompatibilitiesAsync(
        InventoryDbContext context, string oldName, string newName, CancellationToken cancellationToken)
    {
        var oldKey = ReferenceEntry.Normalize(oldName);
        var newKey = ReferenceEntry.Normalize(newName);
        return context.Set<Compatibility>().Where(row => row.NormalizedMachineName == oldKey).ExecuteUpdateAsync(
            row => row.SetProperty(value => value.MachineName, newName).SetProperty(value => value.NormalizedMachineName, newKey),
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareItems.Where(item => item.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;
    }

    public async Task<HardwareSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        var models = context.HardwareModels.AsNoTracking();
        var items = context.HardwareItems.AsNoTracking();

        async Task<IReadOnlyList<string>> DistinctAsync(IQueryable<string?> values)
        {
            var found = await values.Where(value => value != null).Distinct().ToListAsync(cancellationToken);
            return [.. found.OfType<string>().Order(StringComparer.CurrentCultureIgnoreCase)];
        }

        return new HardwareSuggestions(
            Manufacturers: await DistinctAsync(context.Manufacturers.Select(entry => entry.Name)),
            UsedManufacturers: await DistinctAsync(models.Select(model => model.Manufacturer!.Name)),
            Families: await DistinctAsync(context.Families.Select(entry => entry.Name)),
            Categories: await DistinctAsync(context.Categories.Select(entry => entry.Name)),
            PeripheralTypes: await DistinctAsync(context.PeripheralTypes.Select(entry => entry.Name)),
            SoftwareTypes: await DistinctAsync(context.SoftwareTypes.Select(entry => entry.Name)),
            SoftwareGenres: await DistinctAsync(context.SoftwareGenres.Select(entry => entry.Name)),
            Platforms: await DistinctAsync(context.Platforms.Select(entry => entry.Name)),
            WorkTypes: await DistinctAsync(context.WorkTypes.Select(entry => entry.Name)),
            Authors: await DistinctAsync(models.Select(model => model.Authors)),
            Dimensions: await DistinctAsync(models.Select(model => model.Dimensions)),
            WorkLanguages: [.. (await DistinctAsync(items.Select(item => item.Languages))).SelectMany(WorkLanguages.Split)
                .Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)],
            Media: await DistinctAsync(context.SoftwareMedia.Select(entry => entry.Name)),
            MediumFormats: await DistinctAsync(items.Select(item => item.MediumFormat)),
            SoftwareLanguages: await DistinctAsync(items.Select(item => item.SoftwareLanguage)),
            Connectors: await DistinctAsync(models.Select(model => model.Connector)),
            Processors: await DistinctAsync(models.Select(model => model.Processor)),
            Languages: await DistinctAsync(models.Select(model => model.BuiltInLanguage)),
            Locations: await DistinctAsync(context.Locations.Select(entry => entry.Name)),
            Owners: await DistinctAsync(items.Select(item => item.Owner)),
            Sellers: await DistinctAsync(items.Select(item => item.Seller)),
            Accessories: await DistinctAsync(context.Set<Accessory>().Select(accessory => accessory.Name)),
            AccessoryFunctions: await DistinctAsync(context.Set<Accessory>().Select(accessory => accessory.Function)),
            KeyboardLayouts: await DistinctAsync(items.Select(item => item.KeyboardLayout)),
            GraphicsCards: await DistinctAsync(items.Select(item => item.GraphicsCard)),
            OperatingSystems: await DistinctAsync(context.OperatingSystems.Select(entry => entry.Name)),
            StorageTypes: await DistinctAsync(context.Set<StorageDevice>().Select(storage => storage.Type)),
            StorageInterfaces: await DistinctAsync(context.Set<StorageDevice>().Select(storage => storage.Interface)),
            StorageCapacities: await DistinctAsync(context.Set<StorageDevice>().Select(storage => storage.Capacity)),
            Batteries: await DistinctAsync(items.Select(item => item.Battery)),
            SupplyVoltages: await DistinctAsync(items.Select(item => item.SupplyVoltage)),
            SupplyConnectors: await DistinctAsync(items.Select(item => item.SupplyConnector)),
            ModelNames: await DistinctAsync(models.Select(model => model.Name)),
            // Le nom donné dans la collection passe avant celui d'une compatibilité (« Amiga 500 » plutôt que « amiga 500 »).
            MachineNames: [.. (await DistinctAsync(models.Where(model => model.Kind == HardwareKind.Machine).Select(model => model.Name)))
                .Concat(await DistinctAsync(context.Set<Compatibility>().Select(row => row.MachineName)))
                .DistinctBy(ReferenceEntry.Normalize).Order(StringComparer.CurrentCultureIgnoreCase)],
            Borrowers: await DistinctAsync(context.Set<Loan>().Select(loan => loan.Borrower)),
            LoanPurposes: await DistinctAsync(context.Set<Loan>().Select(loan => loan.Purpose)),
            UpkeepTasks: await DistinctAsync(context.Set<Upkeep>().Select(upkeep => upkeep.Task)),
            SpecNames: await DistinctAsync(context.Set<ModelSpec>().Select(spec => spec.Name)),
            LastCountry: await context.Set<Estimate>().OrderByDescending(estimate => estimate.Date)
                .ThenByDescending(estimate => estimate.Id)
                .Select(estimate => estimate.Country).FirstOrDefaultAsync(cancellationToken));
    }
}
