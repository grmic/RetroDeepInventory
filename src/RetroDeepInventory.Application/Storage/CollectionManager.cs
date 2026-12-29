using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Storage;

internal sealed class CollectionManager(
    ICollectionLocation location,
    IStorageInitializer storage,
    IDatabaseImport databases,
    IHardwareStore hardware,
    IAttachmentStore files,
    IAuditLog audit) : ICollectionManager
{
    public CollectionPaths Paths => location.Current;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (location.WasUsed && !File.Exists(Paths.Database))
        {
            throw new CollectionFileException(CollectionFileProblem.Missing, Paths.Database);
        }

        await storage.InitializeAsync(cancellationToken);
        location.Remember();
    }

    public async Task CreateAsync(string database, CancellationToken cancellationToken)
    {
        var path = FreePath(database);
        await SwitchAsync(location.PathsOf(path), () => storage.InitializeAsync(cancellationToken));
        audit.Write(AuditAction.CollectionCreated, path);
    }

    public async Task<int> OpenAsync(string database, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(database);
        if (!File.Exists(path))
        {
            throw new CollectionFileException(CollectionFileProblem.Missing, path);
        }

        await VerifyAsync(path, cancellationToken);
        await SwitchAsync(location.PathsOf(path), () => storage.InitializeAsync(cancellationToken));
        audit.Write(AuditAction.CollectionOpened, path);
        return (await StoredNamesAsync(cancellationToken)).Count(name => files.FindPath(name) is null);
    }

    public async Task MoveDatabaseAsync(string database, CancellationToken cancellationToken)
    {
        var path = FreePath(database);
        await databases.CopyToAsync(path, cancellationToken);
        await SwitchAsync(Paths with { Database = path }, () => storage.InitializeAsync(cancellationToken));
        audit.Write(AuditAction.CollectionMoved, path);
    }

    public async Task<int> MoveFilesAsync(string folder, CancellationToken cancellationToken)
    {
        var target = CheckedFolder(folder);
        var missing = await files.CopyToAsync(target, await StoredNamesAsync(cancellationToken), cancellationToken);
        location.Use(Paths with { Files = target });
        location.Remember();
        audit.Write(AuditAction.FilesMoved, target);
        return missing;
    }

    public void MoveBackups(string folder)
    {
        location.Use(Paths with { Backups = CheckedFolder(folder) });
        location.Remember();
        audit.Write(AuditAction.BackupsMoved, Paths.Backups);
    }

    private async Task SwitchAsync(CollectionPaths next, Func<Task> open)
    {
        var previous = Paths;
        location.Use(next);
        try
        {
            await open();
            location.Remember();
        }
        catch
        {
            location.Use(previous);
            throw;
        }
    }

    /// <summary>Reconstruit la base dans un dossier temporaire : si tout y entre, l'original est sûr.</summary>
    private async Task VerifyAsync(string path, CancellationToken cancellationToken)
    {
        var folder = Directory.CreateTempSubdirectory("retrodeep-verification-").FullName;
        try
        {
            CollectionCheck.Verify(await databases.RebuildAsync(path, Path.Combine(folder, "verifie.db"), cancellationToken));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private async Task<IReadOnlyCollection<string>> StoredNamesAsync(CancellationToken cancellationToken)
    {
        var names = new HashSet<string>();
        foreach (var kind in Enum.GetValues<HardwareKind>())
        {
            names.UnionWith((await hardware.ListAsync(kind, cancellationToken))
                .SelectMany(item => item.Attachments).Select(attachment => attachment.StoredName));
        }

        return names;
    }

    private static string FreePath(string database)
    {
        var path = Path.GetFullPath(Path.HasExtension(database) ? database : database + ".db");
        return Path.Exists(path) ? throw new CollectionFileException(CollectionFileProblem.AlreadyExists, path) : path;
    }

    /// <summary>Un dossier protégé doit échouer maintenant, pas au premier ajout d'une photo.</summary>
    private static string CheckedFolder(string folder)
    {
        var path = Path.GetFullPath(folder);
        Directory.CreateDirectory(path);
        using (File.Create(Path.Combine(path, $".essai-{Guid.NewGuid():N}"), 1, FileOptions.DeleteOnClose))
        {
            return path;
        }
    }
}
