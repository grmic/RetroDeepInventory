using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Data.Sqlite;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Files;
using RetroDeepInventory.Pdf;

namespace RetroDeepInventory.Data.Tests;

/// <summary>Heure réelle, que le test peut avancer.</summary>
internal sealed class ShiftedClock : TimeProvider
{
    public TimeSpan Shift { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
}

/// <summary>Vraie base SQLite dans un dossier temporaire.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("retrodeep-").FullName;
    private readonly ServiceProvider _services;

    public TestDatabase() => _services = CreateServices();

    internal ScriptedAi Ai { get; } = new();

    internal ShiftedClock Clock { get; } = new();

    internal ScriptedWeb Web { get; } = new();

    internal FakeSearch Search { get; } = new();

    public string Folder => Path.Combine(_root, "données");

    public IStorageInitializer Storage => _services.GetRequiredService<IStorageInitializer>();

    public IReferenceListService<Family> Families => _services.GetRequiredService<IReferenceListService<Family>>();

    public T Get<T>()
        where T : notnull => _services.GetRequiredService<T>();

    public string FilesFolder => Path.Combine(Folder, "fichiers");

    public IReferenceListService<Category> Categories => _services.GetRequiredService<IReferenceListService<Category>>();

    /// <summary>Simule une nouvelle exécution de l'application sur la même base.</summary>
    public ServiceProvider CreateServices() => new ServiceCollection()
        .AddApplicationModule()
        .AddSqliteDataModule()
        .AddFilesModule(Folder)
        .AddPdfModule()
        .AddSingleton<TimeProvider>(Clock)
        .AddSingleton<IAiChat>(Ai)
        .AddSingleton<IWebLookup>(Web)
        .AddSingleton<IWebSearch>(Search)
        .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }
}
