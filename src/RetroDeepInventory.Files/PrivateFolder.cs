namespace RetroDeepInventory.Files;

internal static class PrivateFolder
{
    /// <summary>Sous macOS et Linux, seul l'utilisateur peut lire un dossier créé ici. Windows protège déjà son profil.</summary>
    public static void Create(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
