using System.Globalization;
using System.Resources;

namespace RetroDeepInventory.Presentation;

/// <summary>
/// Textes de l'interface. Le français est dans Strings.resx. Une autre langue s'ajoute avec
/// un fichier Strings.xx.resx, et un texte non traduit s'affiche en français.
/// </summary>
public static class Texts
{
    public static ResourceManager Resources { get; } =
        new("RetroDeepInventory.Presentation.Localization.Strings", typeof(Texts).Assembly);

    public static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new ArgumentException($"Texte inconnu : {key}", nameof(key));

    /// <summary>Textes d'une liste, séparés par « | ».</summary>
    public static IReadOnlyList<string> List(string key) => Get(key).Split('|');

    public static string Format(string key, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), values);
}
