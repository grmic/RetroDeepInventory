using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Storage;

internal sealed class AutomaticBackup(
    AppSettings settings, ICollectionLocation location, ICollectionExport export, TimeProvider clock) : IAutomaticBackup, IDisposable
{
    private const string StampFormat = "yyyyMMdd-HHmmss";
    private const string Unfinished = ".partiel";

    private readonly SemaphoreSlim _single = new(1);

    private DateTime Now => clock.GetLocalNow().DateTime;

    public void Dispose() => _single.Dispose();

    public DateTime? FindLast() => FindVersions(location.Current) is [var (_, date), ..] ? date : null;

    public async Task<bool> RunIfDueAsync(bool isStartup, CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            if (!settings.BacksUp || (FindLast() is { } last && !(IsLate(last, isStartup) && HasChangedSince(last))))
            {
                return false;
            }

            await WriteAsync(cancellationToken);
            return true;
        }
        finally
        {
            _single.Release();
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            await WriteAsync(cancellationToken);
        }
        finally
        {
            _single.Release();
        }
    }

    private bool IsLate(DateTime last, bool isStartup) => settings.BackupFrequency switch
    {
        BackupFrequency.Startup => isStartup,
        BackupFrequency.Hourly => last.AddHours(1) <= Now,
        BackupFrequency.Weekly => last.Date.AddDays(7) <= Now,
        BackupFrequency.Monthly => last.Date.AddMonths(1) <= Now,
        _ => last.Date < Now.Date,
    };

    /// <summary>Sans changement, une nouvelle copie identique chasserait une version plus ancienne et utile.</summary>
    private bool HasChangedSince(DateTime last)
    {
        // SQLite écrit d'abord dans le fichier « -wal », puis le vide dans la base.
        var database = new FileInfo(location.Current.Database);
        var journal = new FileInfo(database.FullName + "-wal");
        return database.LastWriteTime >= last || (journal is { Exists: true, Length: > 0 } && journal.LastWriteTime >= last);
    }

    private async Task WriteAsync(CancellationToken cancellationToken)
    {
        // L'emplacement est lu une fois : la collection peut changer pendant l'écriture.
        var paths = location.Current;
        Directory.CreateDirectory(paths.Backups);
        var path = Path.Combine(paths.Backups, PrefixOf(paths) + Now.ToString(StampFormat, CultureInfo.InvariantCulture) + ".zip");
        var unfinished = path + Unfinished;
        try
        {
            // Une version interrompue ne doit jamais passer pour une vraie.
            await using (var destination = CreatePrivate(unfinished))
            {
                await export.WriteAsync(
                    destination,
                    new ExportOptions(Enum.GetValues<PersonalData>().ToDictionary(group => group, _ => PersonalDataTreatment.Keep), string.Empty)
                    {
                        IncludesFiles = settings.BackupIncludesFiles,
                    },
                    null,
                    cancellationToken);
            }

            if (location.Current.Database != paths.Database)
            {
                // Une autre base s'est ouverte pendant l'écriture : cette copie peut mélanger les deux.
                return;
            }

            File.Move(unfinished, path, overwrite: true);
        }
        finally
        {
            File.Delete(unfinished);
        }

        foreach (var (old, _) in FindVersions(paths).Skip(settings.BackupCount))
        {
            File.Delete(old);
        }
    }

    /// <summary>La copie contient les données personnelles : sous macOS et Linux, seul l'utilisateur peut la lire.</summary>
    private static FileStream CreatePrivate(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return new FileStream(path, options);
    }

    /// <summary>Sauvegardes automatiques de cette base, de la plus récente à la plus ancienne.</summary>
    private static List<(string Path, DateTime Date)> FindVersions(CollectionPaths paths)
    {
        if (!Directory.Exists(paths.Backups))
        {
            return [];
        }

        var prefix = PrefixOf(paths);
        var versions = new List<(string Path, DateTime Date)>();
        foreach (var file in Directory.EnumerateFiles(paths.Backups))
        {
            // Tout autre fichier du dossier est ignoré, et n'est donc jamais supprimé.
            var name = Path.GetFileName(file);
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".zip", StringComparison.Ordinal)
                && DateTime.TryParseExact(
                    name[prefix.Length..^4], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                versions.Add((file, date));
            }
        }

        return [.. versions.OrderByDescending(version => version.Date)];
    }

    /// <summary>Deux bases du même nom peuvent partager un dossier de sauvegarde : le code vient de leur chemin.</summary>
    private static string PrefixOf(CollectionPaths paths) =>
        $"{Path.GetFileNameWithoutExtension(paths.Database)}.auto-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(paths.Database)))[..8]}.";
}
