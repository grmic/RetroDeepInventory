using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteHardwareStore(IDbContextFactory<InventoryDbContext> contexts) : IHardwareStore
{
    public async Task<IReadOnlyList<HardwareItem>> ListAsync(HardwareKind kind, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareItems.AsNoTracking().AsSplitQuery()
            .Where(item => item.Model!.Kind == kind)
            .Include(item => item.Model!.Family)
            .Include(item => item.Model!.Category)
            .Include(item => item.Condition)
            .Include(item => item.Location)
            .Include(item => item.Attachments)
            .ToListAsync(cancellationToken);
    }

    public async Task<HardwareItem?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareItems.AsNoTracking().AsSplitQuery()
            .Include(item => item.Model!.Family)
            .Include(item => item.Model!.Category)
            .Include(item => item.Model!.Specs)
            .Include(item => item.Location)
            .Include(item => item.Accessories)
            .Include(item => item.Estimates)
            .Include(item => item.Attachments)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<HardwareModel>> ListModelsAsync(HardwareKind kind, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.HardwareModels.AsNoTracking().AsSplitQuery()
            .Where(model => model.Kind == kind)
            .Include(model => model.Family)
            .Include(model => model.Category)
            .Include(model => model.Specs)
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
        await context.Set<Accessory>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Estimate>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);
        await context.Set<Attachment>().Where(row => row.ItemId == item.Id).ExecuteDeleteAsync(cancellationToken);

        var modelExists = await context.HardwareModels.AnyAsync(row => row.Id == model.Id, cancellationToken);
        var itemExists = await context.HardwareItems.AnyAsync(row => row.Id == item.Id, cancellationToken);
        context.Entry(model).State = modelExists ? EntityState.Modified : EntityState.Added;
        context.Entry(item).State = itemExists ? EntityState.Modified : EntityState.Added;
        context.AddRange(model.Specs);
        context.AddRange(item.Accessories);
        context.AddRange(item.Estimates);
        context.AddRange(item.Attachments);

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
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
            Manufacturers: await DistinctAsync(models.Select(model => model.Manufacturer)),
            Families: await DistinctAsync(context.Families.Select(entry => entry.Name)),
            Categories: await DistinctAsync(context.Categories.Select(entry => entry.Name)),
            PeripheralTypes: await DistinctAsync(models.Select(model => model.PeripheralType)),
            Processors: await DistinctAsync(models.Select(model => model.Processor)),
            Languages: await DistinctAsync(models.Select(model => model.BuiltInLanguage)),
            Locations: await DistinctAsync(context.Locations.Select(entry => entry.Name)),
            Sellers: await DistinctAsync(items.Select(item => item.Seller)),
            Accessories: await DistinctAsync(context.Set<Accessory>().Select(accessory => accessory.Name)),
            SpecNames: await DistinctAsync(context.Set<ModelSpec>().Select(spec => spec.Name)),
            LastCountry: await context.Set<Estimate>().OrderByDescending(estimate => estimate.Date)
                .ThenByDescending(estimate => estimate.Id)
                .Select(estimate => estimate.Country).FirstOrDefaultAsync(cancellationToken));
    }
}
