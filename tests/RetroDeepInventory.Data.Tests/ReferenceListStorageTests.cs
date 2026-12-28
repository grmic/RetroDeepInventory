using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Tests;

public sealed class ReferenceListStorageTests : IDisposable
{
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task First_start_adds_the_starter_lists()
    {
        await _database.Storage.InitializeAsync(None);

        Assert.Equal(
            StarterLists.Families.Order(StringComparer.Ordinal),
            (await _database.Families.ListAsync(None)).Select(item => item.Name).Order(StringComparer.Ordinal));
        Assert.Equal(StarterLists.Categories.Count, (await _database.Categories.ListAsync(None)).Count);
    }

    [Fact]
    public async Task Changes_survive_a_restart_and_deleted_starters_do_not_come_back()
    {
        await _database.Storage.InitializeAsync(None);
        foreach (var item in await _database.Families.ListAsync(None))
        {
            Assert.Equal(ReferenceListOutcome.Success, await _database.Families.DeleteAsync(item.Id, None));
        }

        await _database.Families.AddAsync("Oric", None);

        await using var secondRun = _database.CreateServices();
        await secondRun.GetRequiredService<IStorageInitializer>().InitializeAsync(None);
        var families = await secondRun.GetRequiredService<IReferenceListService<Family>>().ListAsync(None);

        Assert.Equal("Oric", Assert.Single(families).Name);
    }

    [Fact]
    public async Task Refuses_duplicates_whatever_the_case_even_with_accents()
    {
        await _database.Storage.InitializeAsync(None);

        Assert.Equal(ReferenceListOutcome.DuplicateName, await _database.Families.AddAsync(" commodore ", None));
        Assert.Equal(ReferenceListOutcome.Success, await _database.Categories.AddAsync("Mini-ordinateur à clés", None));
        Assert.Equal(ReferenceListOutcome.DuplicateName, await _database.Categories.AddAsync("MINI-ORDINATEUR À CLÉS", None));
    }

    [Fact]
    public async Task Renames_an_entry_and_can_change_only_its_case()
    {
        await _database.Storage.InitializeAsync(None);
        var msx = (await _database.Families.ListAsync(None)).Single(item => item.Name == "MSX");

        Assert.Equal(ReferenceListOutcome.DuplicateName, await _database.Families.RenameAsync(msx.Id, "Atari", None));
        Assert.Equal(ReferenceListOutcome.Success, await _database.Families.RenameAsync(msx.Id, "Msx", None));
        Assert.Contains(await _database.Families.ListAsync(None), item => item == new ReferenceItem(msx.Id, "Msx"));
    }

    [Fact]
    public async Task Reports_missing_entries_and_invalid_names()
    {
        await _database.Storage.InitializeAsync(None);

        Assert.Equal(ReferenceListOutcome.NotFound, await _database.Families.RenameAsync(Guid.NewGuid(), "Oric", None));
        Assert.Equal(ReferenceListOutcome.NotFound, await _database.Families.DeleteAsync(Guid.NewGuid(), None));
        Assert.Equal(ReferenceListOutcome.InvalidName, await _database.Families.AddAsync("  ", None));
    }

    [Fact]
    public async Task Stores_sql_as_plain_text()
    {
        const string hostile = "x'); DROP TABLE Families; --";
        await _database.Storage.InitializeAsync(None);

        Assert.Equal(ReferenceListOutcome.Success, await _database.Families.AddAsync(hostile, None));
        Assert.Contains(await _database.Families.ListAsync(None), item => item.Name == hostile);
    }

    [Fact]
    public async Task Data_folder_is_private()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protège le dossier par le profil de l'utilisateur.");
        await _database.Storage.InitializeAsync(None);

#pragma warning disable CA1416 // Ignoré sous Windows par la ligne ci-dessus.
        var mode = File.GetUnixFileMode(_database.Folder);
#pragma warning restore CA1416
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, mode);
    }
}
