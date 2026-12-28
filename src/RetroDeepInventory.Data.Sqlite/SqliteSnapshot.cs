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
    public async Task<IReadOnlyList<string>> WriteAsync(string path, ExportOptions options, CancellationToken cancellationToken)
    {
        await using (var source = await contexts.CreateDbContextAsync(cancellationToken))
        {
            await source.Database.ExecuteSqlAsync($"VACUUM INTO {path}", cancellationToken);
        }

        var connection = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false };
        await using var copy = new InventoryDbContext(
            new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection.ToString()).Options);
        await copy.Database.OpenConnectionAsync(cancellationToken);
        await FilterAsync(copy, options, cancellationToken);

        // Sans cette reconstruction, les valeurs effacées resteraient lisibles dans les pages libres du fichier.
        await copy.Database.ExecuteSqlRawAsync("VACUUM", cancellationToken);
        return await copy.Set<Attachment>().Select(attachment => attachment.StoredName).ToListAsync(cancellationToken);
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
