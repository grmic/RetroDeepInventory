namespace RetroDeepInventory.Application.Storage;

/// <summary>Choix d'affichage propres à cet ordinateur. Ils ne sont ni dans la base, ni dans ses exports.</summary>
public interface IPreferences
{
    string? Find(string key);

    void Save(string key, string value);
}
