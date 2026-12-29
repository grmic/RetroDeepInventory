using System.Globalization;

namespace RetroDeepInventory.Application.Localization;

/// <summary>Langue de l'interface. Les nombres suivent toujours le système, les dates aussi sauf autre choix (<see cref="DateFormats"/>).</summary>
public static class AppLanguage
{
    public const string French = "fr";
    public const string English = "en";

    /// <summary>Langues traduites.</summary>
    public static IReadOnlyList<string> All { get; } = [French, English];

    public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == English;

    /// <returns>La langue choisie, sinon celle du système si elle est traduite, sinon le français.</returns>
    public static string Resolve(string? chosen, CultureInfo system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return All.FirstOrDefault(language => language == chosen)
            ?? All.FirstOrDefault(language => language == system.TwoLetterISOLanguageName)
            ?? French;
    }

    /// <summary>À appeler au lancement, avant tout affichage.</summary>
    public static void Use(string language) =>
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(language);

    /// <summary>Exécute une lecture de textes dans une autre langue.</summary>
    public static T In<T>(string language, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var current = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            return read();
        }
        finally
        {
            CultureInfo.CurrentUICulture = current;
        }
    }
}
