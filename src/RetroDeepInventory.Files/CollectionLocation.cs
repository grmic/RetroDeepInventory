using System.Text.Json;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files;

/// <summary>Garde les emplacements dans « emplacements.json », dans le dossier de l'application.</summary>
internal sealed class CollectionLocation : ICollectionLocation
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    private readonly string _settingsPath;
    private readonly Lock _lock = new();
    private readonly List<CollectionPaths> _known;

    public CollectionLocation(string folder)
    {
        _settingsPath = Path.Combine(folder, "emplacements.json");
        _known = Load(_settingsPath);
        WasUsed = File.Exists(_settingsPath);
        Current = _known.Count > 0 ? _known[0] : PathsOf(Path.Combine(folder, "collection.db"));
    }

    public CollectionPaths Current { get; private set; }

    public bool WasUsed { get; private set; }

    public CollectionPaths PathsOf(string database)
    {
        lock (_lock)
        {
            var folder = Path.GetDirectoryName(database)!;
            var name = Path.GetFileNameWithoutExtension(database);
            return _known.Find(paths => paths.Database == database)
                ?? new CollectionPaths(database, Path.Combine(folder, name == "collection" ? "fichiers" : $"{name}-fichiers"), folder);
        }
    }

    public void Use(CollectionPaths paths) => Current = paths;

    public void Remember()
    {
        lock (_lock)
        {
            if (WasUsed && _known.Count > 0 && _known[0] == Current)
            {
                return;
            }

            // La première de la liste est la collection ouverte au prochain lancement.
            _known.RemoveAll(paths => paths.Database == Current.Database);
            _known.Insert(0, Current);
            PrivateFolder.Create(Path.GetDirectoryName(_settingsPath)!);
            var temporary = _settingsPath + ".tmp";
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(_known, Format));
            File.Move(temporary, _settingsPath, overwrite: true);
            WasUsed = true;
        }
    }

    /// <summary>Un fichier abîmé ne bloque pas l'application : l'utilisateur choisit de nouveau sa base.</summary>
    private static List<CollectionPaths> Load(string path)
    {
        try
        {
            return File.Exists(path)
                ? [.. (JsonSerializer.Deserialize<List<CollectionPaths?>>(File.ReadAllBytes(path)) ?? []).OfType<CollectionPaths>().Where(IsUsable)]
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsUsable(CollectionPaths paths) =>
        Path.IsPathFullyQualified(paths.Database ?? string.Empty)
        && Path.IsPathFullyQualified(paths.Files ?? string.Empty)
        && Path.IsPathFullyQualified(paths.Backups ?? string.Empty);
}
