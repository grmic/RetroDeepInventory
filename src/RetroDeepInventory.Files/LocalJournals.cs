using System.Globalization;
using System.Text;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files;

/// <summary>Un fichier par mois pour l'audit, un par jour pour les autres journaux. Les plus anciens sont supprimés.</summary>
internal sealed class LocalJournals(string folder, IPreferences preferences, TimeProvider clock) : IJournalFiles
{
    /// <summary>Un journal bavard, ou une attaque du serveur web, ne doit pas remplir le disque.</summary>
    private const long MaxDailySize = 50 * 1024 * 1024;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private readonly Lock _lock = new();
    private DateOnly _cleanedOn;

    public string Folder { get; } = Path.Combine(folder, "journaux");

    public bool HasFailed { get; private set; }

    public void Append(JournalKind kind, string line)
    {
        lock (_lock)
        {
            try
            {
                var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
                PrivateFolder.Create(Folder);
                if (_cleanedOn != today)
                {
                    _cleanedOn = today;
                    RemoveOld(today);
                }

                // Le logiciel et une commande peuvent écrire en même temps : la ligne part en une seule fois.
                using var file = new FileStream(
                    Path.Combine(Folder, NameOf(kind, today)), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
                if (kind == JournalKind.Audit || file.Length < MaxDailySize)
                {
                    file.Write(Utf8.GetBytes(OnOneLine(line) + "\n"));
                }

                HasFailed = false;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                HasFailed = true;
            }
        }
    }

    public IReadOnlyList<string> ReadLast(JournalKind kind, int count, Func<string, bool>? filter)
    {
        var found = new List<string>();
        try
        {
            foreach (var path in FilesOf(kind).OrderDescending(StringComparer.Ordinal))
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(file, Utf8);
                var last = new Queue<string>();
                while (reader.ReadLine() is { } line)
                {
                    if (line.Length > 0 && (filter is null || filter(line)))
                    {
                        last.Enqueue(line);
                        if (last.Count > count - found.Count)
                        {
                            last.Dequeue();
                        }
                    }
                }

                found.AddRange(last.Reverse());
                if (found.Count >= count)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Un fichier illisible n'empêche pas de montrer les autres lignes.
        }

        return found;
    }

    private string[] FilesOf(JournalKind kind) => Directory.Exists(Folder) ? Directory.GetFiles(Folder, PrefixOf(kind) + "*") : [];

    private void RemoveOld(DateOnly today)
    {
        if (new AppSettings(preferences).JournalMonths is not (> 0 and var months))
        {
            return;
        }

        var limit = today.AddMonths(-months);
        foreach (var kind in Enum.GetValues<JournalKind>())
        {
            foreach (var path in FilesOf(kind))
            {
                var stamp = Path.GetFileNameWithoutExtension(path)[PrefixOf(kind).Length..];
                var isKnown = kind == JournalKind.Audit
                    ? DateOnly.TryParseExact(stamp, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    : DateOnly.TryParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
                if (isKnown && (kind == JournalKind.Audit ? day.AddMonths(1) : day) <= limit)
                {
                    File.Delete(path);
                }
            }
        }
    }

    private static string PrefixOf(JournalKind kind) => kind switch
    {
        JournalKind.Audit => "audit-",
        JournalKind.Access => "acces-",
        _ => "logiciel-",
    };

    private static string NameOf(JournalKind kind, DateOnly day) => PrefixOf(kind)
        + day.ToString(kind == JournalKind.Audit ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture)
        + (kind == JournalKind.Audit ? ".jsonl" : ".log");

    /// <summary>Un texte reçu ne peut pas ajouter une fausse ligne au journal.</summary>
    private static string OnOneLine(string text) => string.Concat(text.ReplaceLineEndings(" | ").Select(letter => char.IsControl(letter) ? ' ' : letter));
}
