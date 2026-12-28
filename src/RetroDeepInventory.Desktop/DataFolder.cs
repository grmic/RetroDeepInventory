namespace RetroDeepInventory.Desktop;

/// <summary>Dossier des données de l'utilisateur, propre à chaque système.</summary>
internal static class DataFolder
{
    /// <summary>Permet de choisir un autre dossier, par exemple pour un essai.</summary>
    public const string OverrideVariable = "RETRODEEPINVENTORY_DATA";

    public static string Resolve()
    {
        var chosen = Environment.GetEnvironmentVariable(OverrideVariable);
        return string.IsNullOrWhiteSpace(chosen)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                "RetroDeepInventory")
            : Path.GetFullPath(chosen);
    }
}
