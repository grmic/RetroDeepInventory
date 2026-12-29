using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Storage;

internal sealed class AutomaticBackup(
    AppSettings settings, ICollectionLocation location, ICollectionExport export, IAccountArchive accounts, ServerFolder server, TimeProvider clock) : IAutomaticBackup, IDisposable
{
    private const string StampFormat = "yyyyMMdd-HHmmss";
    private const string Unfinished = ".partiel";
    private const string Collection = ".zip";

    private readonly SemaphoreSlim _single = new(1);

    private DateTime Now => clock.GetLocalNow().DateTime;

    public void Dispose() => _single.Dispose();

    public DateTime? FindLast() => FindVersions(location.Current.Backups, PrefixOf(location.Current), Collection) is [var (_, date), ..] ? date : null;

    public async Task<bool> RunIfDueAsync(bool isStartup, CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            if (!settings.BacksUp)
            {
                return false;
            }

            var isDue = FindLast() is not { } last || (IsLate(last, isStartup) && HasChangedSince(last));
            if (isDue)
            {
                await WriteAsync(cancellationToken);
            }

            return await WriteAccountsAsync(date => IsLate(date, isStartup), cancellationToken) || isDue;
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
            await WriteAccountsAsync(_ => true, cancellationToken);
        }
        finally
        {
            _single.Release();
        }
    }

    /// <summary>Les comptes web ont leur propre fichier : la collection et ses exports n'en contiennent aucun.</summary>
    private async Task<bool> WriteAccountsAsync(Func<DateTime, bool> isLate, CancellationToken cancellationToken)
    {
        var folder = location.Current.Backups;
        var prefix = $"comptes-web.auto-{CodeOf(server.Path)}.";
        var last = FindVersions(folder, prefix, IAccountArchive.Extension).FirstOrDefault();
        if ((last.Path is not null && !isLate(last.Date))
            || await accounts.ReadAsync(cancellationToken) is not { } content
            || (last.Path is not null && await HoldsAsync(last.Path, content, cancellationToken)))
        {
            return false;
        }

        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, prefix + Now.ToString(StampFormat, CultureInfo.InvariantCulture) + IAccountArchive.Extension);
        try
        {
            await using (var destination = CreatePrivate(path + Unfinished))
            {
                await destination.WriteAsync(content, cancellationToken);
            }

            File.Move(path + Unfinished, path, overwrite: true);
        }
        finally
        {
            File.Delete(path + Unfinished);
        }

        DeleteOld(folder, prefix, IAccountArchive.Extension);
        return true;
    }

    private static async Task<bool> HoldsAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        var known = await File.ReadAllBytesAsync(path, cancellationToken);
        return content.AsSpan().SequenceEqual(known);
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
        var path = Path.Combine(paths.Backups, PrefixOf(paths) + Now.ToString(StampFormat, CultureInfo.InvariantCulture) + Collection);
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
                        IsBackup = true,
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

        DeleteOld(paths.Backups, PrefixOf(paths), Collection);
    }

    private void DeleteOld(string folder, string prefix, string extension)
    {
        foreach (var (old, _) in FindVersions(folder, prefix, extension).Skip(settings.BackupCount))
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

    /// <summary>Sauvegardes automatiques de cette série, de la plus récente à la plus ancienne.</summary>
    private static List<(string Path, DateTime Date)> FindVersions(string folder, string prefix, string extension)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var versions = new List<(string Path, DateTime Date)>();
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            // Tout autre fichier du dossier est ignoré, et n'est donc jamais supprimé.
            var name = Path.GetFileName(file);
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(extension, StringComparison.Ordinal)
                && DateTime.TryParseExact(
                    name[prefix.Length..^extension.Length], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                versions.Add((file, date));
            }
        }

        return [.. versions.OrderByDescending(version => version.Date)];
    }

    /// <summary>Deux bases du même nom peuvent partager un dossier de sauvegarde : le code vient de leur chemin.</summary>
    private static string PrefixOf(CollectionPaths paths) =>
        $"{Path.GetFileNameWithoutExtension(paths.Database)}.auto-{CodeOf(paths.Database)}.";

    private static string CodeOf(string path) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..8];
}
