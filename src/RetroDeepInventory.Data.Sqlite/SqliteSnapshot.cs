using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Copie la base, puis retire de la copie les données personnelles que l'utilisateur ne veut pas donner.</summary>
internal sealed class SqliteSnapshot(IDbContextFactory<InventoryDbContext> contexts) : IDatabaseSnapshot
{
    public async Task<SnapshotContent> WriteAsync(string path, ExportOptions options, CancellationToken cancellationToken)
    {
        await using (var source = await contexts.CreateDbContextAsync(cancellationToken))
        {
            await source.Database.ExecuteSqlAsync($"VACUUM INTO {path}", cancellationToken);
        }

        var connection = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false };
        await using var copy = new InventoryDbContext(
            new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection.ToString()).Options);
        await copy.Database.OpenConnectionAsync(cancellationToken);
        var excluded = options.For(PersonalData.Records) == PersonalDataTreatment.Exclude ? await RemovePersonalRecordsAsync(copy, cancellationToken) : 0;

        // Une requête peut citer n'importe quel champ : « vendeur:Dupont » trahirait un nom retiré ailleurs.
        if (Enum.GetValues<PersonalData>().Any(group => group != PersonalData.Conversations && options.For(group) != PersonalDataTreatment.Keep))
        {
            await copy.SavedQueries.ExecuteDeleteAsync(cancellationToken);
        }

        await FilterAsync(copy, options, cancellationToken);

        // Sans cette reconstruction, les valeurs effacées resteraient lisibles dans les pages libres du fichier.
        await copy.Database.ExecuteSqlRawAsync("VACUUM", cancellationToken);
        return new SnapshotContent(
            await copy.Set<Attachment>().Select(attachment => attachment.StoredName).ToListAsync(cancellationToken), excluded);
    }

    /// <summary>Retire les fiches personnelles, avec les modèles et les fabricants qu'elles sont seules à utiliser : leur nom y resterait lisible.</summary>
    private static async Task<int> RemovePersonalRecordsAsync(InventoryDbContext copy, CancellationToken cancellationToken)
    {
        var models = await copy.HardwareItems.Where(item => item.IsPersonal).Select(item => item.ModelId).Distinct().ToListAsync(cancellationToken);
        var manufacturers = await copy.HardwareModels.Where(model => models.Contains(model.Id) && model.ManufacturerId != null)
            .Select(model => model.ManufacturerId!.Value).Distinct().ToListAsync(cancellationToken);
        var count = await copy.HardwareItems.Where(item => item.IsPersonal).ExecuteDeleteAsync(cancellationToken);
        await copy.HardwareModels.Where(model => models.Contains(model.Id) && !copy.HardwareItems.Any(item => item.ModelId == model.Id))
            .ExecuteDeleteAsync(cancellationToken);
        await copy.Manufacturers.Where(entry => manufacturers.Contains(entry.Id) && !copy.HardwareModels.Any(model => model.ManufacturerId == entry.Id))
            .ExecuteDeleteAsync(cancellationToken);
        return count;
    }

    private static async Task FilterAsync(InventoryDbContext copy, ExportOptions options, CancellationToken cancellationToken)
    {
        RegisterAnonymizer((SqliteConnection)copy.Database.GetDbConnection(), options.PersonLabel);
        var updates = new List<string>();
        var deletions = new List<string>();
        foreach (var entity in copy.Model.GetEntityTypes())
        {
            var table = Quote(entity.GetTableName()!);
            if (entity.ClrType.GetCustomAttribute<PersonalDataAttribute>() is { } all
                && options.For(all.Group) == PersonalDataTreatment.Exclude)
            {
                deletions.Add($"DELETE FROM {table}");
                continue;
            }

            foreach (var property in entity.GetProperties())
            {
                if (property.PropertyInfo?.GetCustomAttribute<PersonalDataAttribute>() is not { } personal)
                {
                    continue;
                }

                var column = Quote(property.GetColumnName());
                switch (options.For(personal.Group))
                {
                    case PersonalDataTreatment.Anonymize:
                        updates.Add($"UPDATE {table} SET {column} = anonymize({column}) WHERE {column} IS NOT NULL");
                        break;
                    case PersonalDataTreatment.Exclude when property.IsNullable:
                        updates.Add($"UPDATE {table} SET {column} = NULL");
                        break;
                    case PersonalDataTreatment.Exclude:
                        deletions.Add($"DELETE FROM {table}");
                        break;
                }
            }
        }

        // Les liens sont effacés avant les lignes qu'ils désignent.
        await using var transaction = await copy.Database.BeginTransactionAsync(cancellationToken);
        foreach (var statement in updates.Concat(deletions))
        {
            await copy.Database.ExecuteSqlRawAsync(statement, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static void RegisterAnonymizer(SqliteConnection connection, string label)
    {
        var known = new Dictionary<string, string>();
        connection.CreateFunction("anonymize", (string name) =>
        {
            var key = ReferenceEntry.Normalize(name);
            if (!known.TryGetValue(key, out var neutral))
            {
                neutral = string.Format(CultureInfo.InvariantCulture, label, known.Count + 1);
                known.Add(key, neutral);
            }

            return neutral;
        });
    }

    private static string Quote(string name) => $"\"{name.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
