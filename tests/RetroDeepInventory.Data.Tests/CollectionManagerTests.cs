using Microsoft.Data.Sqlite;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class CollectionManagerTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];
    private readonly TestDatabase _database = new();

    private ICollectionManager Manager => _database.Get<ICollectionManager>();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await Manager.StartAsync(None);
        await Hardware.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Machine,
                Name = "Amiga 500",
                Attachments =
                [
                    new(Guid.NewGuid(), AttachmentKind.Photo, "face.png", true, null,
                        new AttachmentSource("face.png", () => Task.FromResult<Stream>(new MemoryStream(Png)))),
                ],
            },
            true,
            None);
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Every_part_can_move_and_is_found_at_the_next_start()
    {
        var before = Manager.Paths;
        await Manager.MoveDatabaseAsync(InFolder("disque", "base.db"), None);
        Assert.Equal(0, await Manager.MoveFilesAsync(InFolder("photos"), None));
        Manager.MoveBackups(InFolder("copies"));
        await _database.Get<IDatabaseImport>().BackUpAsync(None);

        Assert.True(File.Exists(before.Database));
        Assert.Single(Directory.GetFiles(before.Files));
        Assert.Single(Directory.GetFiles(InFolder("photos")));
        Assert.Single(Directory.GetFiles(InFolder("copies"), "base.*.sauvegarde.db"));

        await using var secondRun = _database.CreateServices();
        var manager = (ICollectionManager)secondRun.GetService(typeof(ICollectionManager))!;
        Assert.Equal(new CollectionPaths(InFolder("disque", "base.db"), InFolder("photos"), InFolder("copies")), manager.Paths);
        await manager.StartAsync(None);
        Assert.Single(await ((IHardwareService)secondRun.GetService(typeof(IHardwareService))!).SearchAsync(HardwareKind.Machine, null, None));
    }

    [Fact]
    public async Task Each_database_keeps_its_own_locations()
    {
        await Manager.MoveFilesAsync(InFolder("photos"), None);
        var first = Manager.Paths;
        await Manager.CreateAsync(InFolder("autre"), None);
        Assert.Equal(new CollectionPaths(InFolder("autre.db"), InFolder("autre-fichiers"), _database.Folder), Manager.Paths);
        Assert.Empty(await Hardware.SearchAsync(HardwareKind.Machine, null, None));

        Assert.Equal(0, await Manager.OpenAsync(first.Database, None));
        Assert.Equal(first, Manager.Paths);
    }

    [Fact]
    public async Task Missing_photos_are_counted_then_found_in_their_folder()
    {
        var before = Manager.Paths;
        await Manager.MoveDatabaseAsync(InFolder("disque", "base.db"), None);
        await Manager.CreateAsync(InFolder("vide.db"), None);
        File.Copy(InFolder("disque", "base.db"), InFolder("recue.db"));

        Assert.Equal(1, await Manager.OpenAsync(InFolder("recue.db"), None));
        Assert.Equal(0, await Manager.MoveFilesAsync(before.Files, None));
    }

    [Fact]
    public async Task An_existing_file_is_never_replaced()
    {
        await File.WriteAllTextAsync(InFolder("notes.db"), "important", None);
        Assert.Equal(CollectionFileProblem.AlreadyExists, await ProblemAsync(() => Manager.CreateAsync(InFolder("notes.db"), None)));
        Assert.Equal(CollectionFileProblem.AlreadyExists, await ProblemAsync(() => Manager.MoveDatabaseAsync(InFolder("notes"), None)));
        Assert.Equal("important", await File.ReadAllTextAsync(InFolder("notes.db"), None));
    }

    [Fact]
    public async Task An_unsafe_or_foreign_file_is_refused_and_the_collection_stays_open()
    {
        var before = Manager.Paths;
        await File.WriteAllTextAsync(InFolder("texte.db"), "Ceci n'est pas une base de données, mais un simple texte.", None);
        Assert.Equal(
            ImportProblem.NotAnExport,
            (await Assert.ThrowsAsync<ImportRejectedException>(() => Manager.OpenAsync(InFolder("texte.db"), None))).Problem);

        await _database.Get<IDatabaseImport>().CopyToAsync(InFolder("piege.db"), None);
        await using (var connection = new SqliteConnection($"Data Source={InFolder("piege.db")};Pooling=False"))
        {
            await connection.OpenAsync(None);
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER piege AFTER INSERT ON Families BEGIN DELETE FROM HardwareItems; END";
            await command.ExecuteNonQueryAsync(None);
        }

        Assert.Equal(
            ImportProblem.UnsafeContent,
            (await Assert.ThrowsAsync<ImportRejectedException>(() => Manager.OpenAsync(InFolder("piege.db"), None))).Problem);
        Assert.Equal(CollectionFileProblem.Missing, await ProblemAsync(() => Manager.OpenAsync(InFolder("absente.db"), None)));
        Assert.Equal(before, Manager.Paths);
        Assert.Single(await Hardware.SearchAsync(HardwareKind.Machine, null, None));
    }

    [Fact]
    public async Task Damaged_settings_do_not_create_an_empty_collection_elsewhere()
    {
        await File.WriteAllTextAsync(Path.Combine(_database.Folder, "emplacements.json"), "{ abîmé", None);
        await using var secondRun = _database.CreateServices();
        var manager = (ICollectionManager)secondRun.GetService(typeof(ICollectionManager))!;
        await manager.StartAsync(None);
        Assert.Equal(Path.Combine(_database.Folder, "collection.db"), manager.Paths.Database);
    }

    private static async Task<CollectionFileProblem> ProblemAsync(Func<Task> action) =>
        (await Assert.ThrowsAsync<CollectionFileException>(action)).Problem;

    private string InFolder(params string[] parts)
    {
        var path = Path.Combine([_database.Folder, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }
}
