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

namespace RetroDeepInventory.Data.Tests;

/// <summary>Vraie base SQLite dans un dossier temporaire.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("retrodeep-").FullName;
    private readonly ServiceProvider _services;

    public TestDatabase() => _services = CreateServices();

    internal ScriptedAi Ai { get; } = new();

    internal ScriptedWeb Web { get; } = new();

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
        .AddSingleton<IAiChat>(Ai)
        .AddSingleton<IWebLookup>(Web)
        .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }
}
