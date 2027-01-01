using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>
/// N'ouvre jamais une base reçue comme base de travail. Ses données sont recopiées dans une base neuve,
/// dont la structure vient de l'application : un déclencheur ou une vue cachée ne peut pas entrer.
/// </summary>
internal sealed class SqliteImport(IDbContextFactory<InventoryDbContext> contexts, SqliteBackup backup) : IDatabaseImport
{
    private const string HistoryTable = "__EFMigrationsHistory";

    public async Task<IReadOnlyList<HardwareItem>> RebuildAsync(
        string untrustedPath, string cleanPath, CancellationToken cancellationToken)
    {
        try
        {
            var version = await CheckSourceAsync(untrustedPath, cancellationToken);
            await using var clean = CreateContext(cleanPath);
            UpgradeFunctions.AddTo(clean);
            var migrator = clean.GetService<IMigrator>();
            await migrator.MigrateAsync(version, cancellationToken);
            await CopyRowsAsync(clean, untrustedPath, cancellationToken);
            await migrator.MigrateAsync(null, cancellationToken);
            return await ReadAsync(clean, cancellationToken);
        }
        catch (Exception exception) when (exception is SqliteException or InvalidOperationException or FormatException
            or InvalidCastException or OverflowException or ArgumentException)
        {
            var isDatabase = exception is not SqliteException { SqliteErrorCode: 26 };
            throw new ImportRejectedException(
                isDatabase ? ImportProblem.UnsafeContent : ImportProblem.NotAnExport, null, exception);
        }
    }

    public async Task CopyToAsync(string path, CancellationToken cancellationToken)
    {
        await using var current = await contexts.CreateDbContextAsync(cancellationToken);
        await current.Database.ExecuteSqlAsync($"VACUUM INTO {path}", cancellationToken);
    }

    public async Task BackUpAsync(CancellationToken cancellationToken)
    {
        await using var current = await contexts.CreateDbContextAsync(cancellationToken);
        await backup.CreateAsync(current, cancellationToken);
    }

    public async Task ReplaceAsync(string cleanPath, CancellationToken cancellationToken)
    {
        await using var current = await contexts.CreateDbContextAsync(cancellationToken);
        await backup.CreateAsync(current, cancellationToken);

        // La copie passe par SQLite, qui remplace tout ou rien, même si l'application s'arrête au milieu.
        await using var source = Open(cleanPath, SqliteOpenMode.ReadOnly);
        await source.OpenAsync(cancellationToken);
        await current.Database.OpenConnectionAsync(cancellationToken);
        source.BackupDatabase((SqliteConnection)current.Database.GetDbConnection());
    }

    /// <returns>Dernière mise à jour de structure appliquée à la base reçue.</returns>
    private static async Task<string> CheckSourceAsync(string path, CancellationToken cancellationToken)
    {
        await using var source = Open(path, SqliteOpenMode.ReadOnly);
        await source.OpenAsync(cancellationToken);
        await ExecuteAsync(source, "PRAGMA trusted_schema = OFF; PRAGMA cell_size_check = ON;", cancellationToken);

        var kinds = await ReadColumnAsync(
            source, "SELECT type || ':' || name || ':' || coalesce(sql, '') FROM sqlite_master", cancellationToken);
        if (kinds.Exists(entry => entry.StartsWith("view:", StringComparison.Ordinal)
            || entry.StartsWith("trigger:", StringComparison.Ordinal)
            || entry.Contains("CREATE VIRTUAL", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Vue, déclencheur ou table virtuelle.");
        }

        if (!kinds.Exists(entry => entry.StartsWith($"table:{HistoryTable}:", StringComparison.Ordinal)))
        {
            throw new ImportRejectedException(ImportProblem.NotAnExport);
        }

        if (await ReadColumnAsync(source, "PRAGMA integrity_check(1)", cancellationToken) is not ["ok"])
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Base abîmée.");
        }

        await using var reference = CreateContext(":memory:");
        var known = reference.Database.GetMigrations().ToList();
        var applied = await ReadColumnAsync(source, $"SELECT MigrationId FROM {HistoryTable} ORDER BY MigrationId", cancellationToken);
        if (applied.Count == 0)
        {
            throw new ImportRejectedException(ImportProblem.NotAnExport);
        }

        return applied.SequenceEqual(known.Take(applied.Count))
            ? applied[^1]
            : throw new ImportRejectedException(
                applied.Except(known).Any() ? ImportProblem.NewerVersion : ImportProblem.UnsafeContent);
    }

    /// <summary>Recopie table par table et colonne par colonne, d'après la structure connue de l'application.</summary>
    private static async Task CopyRowsAsync(InventoryDbContext clean, string sourcePath, CancellationToken cancellationToken)
    {
        await clean.Database.OpenConnectionAsync(cancellationToken);
        var target = (SqliteConnection)clean.Database.GetDbConnection();
        await ExecuteAsync(target, "PRAGMA trusted_schema = OFF; PRAGMA foreign_keys = OFF;", cancellationToken);
        await using (var attach = target.CreateCommand())
        {
            attach.CommandText = "ATTACH DATABASE $path AS recu";
            attach.Parameters.AddWithValue("$path", sourcePath);
            await attach.ExecuteNonQueryAsync(cancellationToken);
        }

        var tables = await ReadColumnAsync(
            target,
            "SELECT name FROM main.sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite~_%' ESCAPE '~' AND name NOT LIKE '~_~_EF%' ESCAPE '~'",
            cancellationToken);
        foreach (var table in tables)
        {
            var columns = string.Join(", ", (await ReadColumnAsync(
                target, $"SELECT name FROM pragma_table_info('{table}', 'main')", cancellationToken)).Select(name => $"\"{name}\""));
            await CheckTypesAsync(target, table, cancellationToken);
            await ExecuteAsync(
                target, $"INSERT INTO main.\"{table}\" ({columns}) SELECT {columns} FROM recu.\"{table}\"", cancellationToken);
        }

        if ((await ReadColumnAsync(target, "SELECT \"table\" FROM pragma_foreign_key_check", cancellationToken)).Count > 0)
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Lien vers une ligne absente.");
        }

        await ExecuteAsync(target, "DETACH DATABASE recu; PRAGMA foreign_keys = ON;", cancellationToken);
    }

    /// <summary>SQLite accepte un texte dans une colonne de nombres, puis le lit comme zéro sans prévenir.</summary>
    private static async Task CheckTypesAsync(SqliteConnection target, string table, CancellationToken cancellationToken)
    {
        var checks = await ReadColumnAsync(
            target,
            $"""SELECT 'typeof("' || name || '") NOT IN (''null'', ''' || lower(type) || ''')' FROM pragma_table_info('{table}', 'main')""",
            cancellationToken);
        var wrong = await ReadColumnAsync(
            target, $"SELECT 'x' FROM recu.\"{table}\" WHERE {string.Join(" OR ", checks)} LIMIT 1", cancellationToken);
        if (wrong.Count > 0)
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Valeur d'un type inattendu.");
        }
    }

    /// <summary>Lit toutes les données : une valeur d'un mauvais type échoue ici, pas plus tard dans l'application.</summary>
    private static async Task<IReadOnlyList<HardwareItem>> ReadAsync(InventoryDbContext clean, CancellationToken cancellationToken)
    {
        var entries = new List<ReferenceEntry>();
        entries.AddRange(await clean.Manufacturers.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.Families.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.Categories.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.PeripheralTypes.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.SoftwareTypes.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.SoftwareGenres.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.Platforms.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.WorkTypes.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.SoftwareMedia.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.OperatingSystems.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.Conditions.AsNoTracking().ToListAsync(cancellationToken));
        entries.AddRange(await clean.Locations.AsNoTracking().ToListAsync(cancellationToken));
        var queries = await clean.SavedQueries.AsNoTracking().ToListAsync(cancellationToken);
        entries.AddRange(queries);
        if (queries.Exists(entry => !SavedQuery.IsValidQuery(entry.Query)))
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Requête invalide.");
        }

        if (entries.Exists(entry =>
            !ReferenceEntry.IsValidName(entry.Name) || entry.NormalizedName != ReferenceEntry.Normalize(entry.Name)))
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Nom de liste invalide.");
        }

        var conversations = await clean.Set<Conversation>().AsNoTracking().Include(row => row.Messages).ToListAsync(cancellationToken);
        if (conversations.Exists(row => row.Title.Length is 0 or > Conversation.MaxTitleLength
            || row.Messages.Exists(message => !Enum.IsDefined(message.Role)
                || message.Text.Length is 0 or > ConversationMessage.MaxTextLength
                || message.Model?.Length > HardwareValidator.MaxLongText

                // La source d'une réponse s'ouvre dans le navigateur : rien d'autre qu'une page web n'est accepté.
                || (message.Source is not null && message.Source.Split('\n').Any(line => ConversationMessage.ParseSource(line) is null)))))
        {
            throw new ImportRejectedException(ImportProblem.UnsafeContent, "Conversation invalide.");
        }

        await clean.Settings.AsNoTracking().ToListAsync(cancellationToken);
        await clean.HardwareModels.AsNoTracking().Include(model => model.Specs).Include(model => model.Compatibilities)
            .AsSplitQuery().ToListAsync(cancellationToken);
        return await clean.CompleteItems().ToListAsync(cancellationToken);
    }

    private static InventoryDbContext CreateContext(string path) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(Open(path, SqliteOpenMode.ReadWriteCreate).ConnectionString).Options);

    private static SqliteConnection Open(string path, SqliteOpenMode mode) => new(new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = mode,
        ForeignKeys = true,
        Pooling = false,
    }.ToString());

    private static async Task ExecuteAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Les noms viennent de la structure créée par l'application, jamais de la base reçue.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<List<string>> ReadColumnAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Même règle que ci-dessus.
        command.CommandText = sql;
#pragma warning restore CA2100
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(reader.IsDBNull(0) ? string.Empty : reader.GetString(0));
        }

        return values;
    }
}
