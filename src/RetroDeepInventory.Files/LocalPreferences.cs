using System.Text.Json;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files;

/// <summary>Garde les choix d'affichage dans « affichage.json ». Un fichier abîmé rend les choix par défaut.</summary>
internal sealed class LocalPreferences(string folder) : IPreferences
{
    private readonly string _path = Path.Combine(folder, "affichage.json");
    private readonly Lock _lock = new();
    private Dictionary<string, string>? _values;

    public string? Find(string key)
    {
        lock (_lock)
        {
            return Values().GetValueOrDefault(key);
        }
    }

    public void Save(string key, string value)
    {
        lock (_lock)
        {
            var values = Values();
            if (values.GetValueOrDefault(key) == value)
            {
                return;
            }

            values[key] = value;
            PrivateFolder.Create(folder);
            File.WriteAllBytes(_path + ".tmp", JsonSerializer.SerializeToUtf8Bytes(values));
            File.Move(_path + ".tmp", _path, overwrite: true);
        }
    }

    private Dictionary<string, string> Values()
    {
        try
        {
            return _values ??= File.Exists(_path)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(_path)) ?? []
                : [];
        }
        catch (JsonException)
        {
            return _values = [];
        }
    }
}
