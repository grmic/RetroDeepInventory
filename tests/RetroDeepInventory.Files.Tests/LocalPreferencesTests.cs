using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files.Tests;

public sealed class LocalPreferencesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("retrodeep-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Values_survive_a_restart_and_a_damaged_file_is_ignored()
    {
        Open().Save("vue", "liste");
        Assert.Equal("liste", Open().Find("vue"));

        File.WriteAllText(Path.Combine(_root, "affichage.json"), "{abîmé");
        Assert.Null(Open().Find("vue"));
        Open().Save("vue", "fiches");
        Assert.Equal("fiches", Open().Find("vue"));
    }

    private IPreferences Open() =>
        new ServiceCollection().AddFilesModule(_root).BuildServiceProvider().GetRequiredService<IPreferences>();
}
