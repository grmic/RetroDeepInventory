using Microsoft.Data.Sqlite;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Tests;

public sealed class UpgradeTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task First_version_is_backed_up_then_upgraded_with_its_data()
    {
        // Base telle que créée par la première version, avant les machines.
        Directory.CreateDirectory(_database.Folder);
        await using (var connection = new SqliteConnection($"Data Source={Path.Combine(_database.Folder, "collection.db")}"))
        {
            await connection.OpenAsync(CancellationToken.None);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE "__EFMigrationsHistory" ("MigrationId" TEXT NOT NULL PRIMARY KEY, "ProductVersion" TEXT NOT NULL);
                INSERT INTO "__EFMigrationsHistory" VALUES ('20261228192907_Initial', '10.0.16');
                CREATE TABLE "Families" ("Id" TEXT NOT NULL PRIMARY KEY, "Name" TEXT NOT NULL, "NormalizedName" TEXT NOT NULL);
                CREATE TABLE "Categories" ("Id" TEXT NOT NULL PRIMARY KEY, "Name" TEXT NOT NULL, "NormalizedName" TEXT NOT NULL);
                CREATE TABLE "Settings" ("Key" TEXT NOT NULL PRIMARY KEY, "Value" TEXT NOT NULL);
                INSERT INTO "Settings" VALUES ('starter-lists-added', '1');
                INSERT INTO "Families" VALUES ('0193F000-0000-7000-8000-000000000001', 'Oric', 'ORIC');
                """;
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }

        await _database.Storage.InitializeAsync(CancellationToken.None);

        Assert.Equal("Oric", Assert.Single(await _database.Families.ListAsync(CancellationToken.None)).Name);
        Assert.NotEmpty(await _database.Get<IReferenceListService<Condition>>().ListAsync(CancellationToken.None));
        Assert.NotEmpty(await _database.Get<IReferenceListService<WorkType>>().ListAsync(CancellationToken.None));
        Assert.Single(Directory.GetFiles(_database.Folder, "*.sauvegarde.db"));
    }
}
