using System.Globalization;

namespace RetroDeepInventory.Application.Localization;

/// <summary>Écriture des dates choisie par l'utilisateur. Sans choix, elle suit le système ou la langue du navigateur.</summary>
public static class DateFormats
{
    private static (string Pattern, string Separator) _usual;

    public static IReadOnlyList<string> All { get; } = ["dd.MM.yyyy", "dd/MM/yyyy", "dd-MM-yyyy", "MM/dd/yyyy", "yyyy-MM-dd"];

    /// <returns>Le format s'il est proposé, sinon <see langword="null"/>.</returns>
    public static string? Known(string? format) => All.FirstOrDefault(known => known == format);

    /// <summary>À appeler au lancement, puis à chaque changement. Tout ce qui s'affiche ensuite suit ce format.</summary>
    public static void Use(string? format)
    {
        // Une seule culture modifiable, commune à tous les fils : le changement vaut aussitôt partout.
        if (CultureInfo.DefaultThreadCurrentCulture is not { IsReadOnly: false } culture)
        {
            culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
            _usual = (culture.DateTimeFormat.ShortDatePattern, culture.DateTimeFormat.DateSeparator);
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = culture;
        }

        Write(culture, Known(format) is { } known ? (known, SeparatorOf(known)) : _usual);
    }

    /// <summary>Signe entre le jour, le mois et l'année d'un format proposé.</summary>
    internal static string SeparatorOf(string format) => format.First(sign => !char.IsAsciiLetter(sign)).ToString();

    /// <summary>Culture d'une seule demande du navigateur.</summary>
    public static CultureInfo In(CultureInfo culture, string? format)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (Known(format) is not { } known)
        {
            return culture;
        }

        var changed = (CultureInfo)culture.Clone();
        Write(changed, (known, SeparatorOf(known)));
        return changed;
    }

    // Dans un format, « / » vaut le séparateur de la culture : les deux changent ensemble.
    private static void Write(CultureInfo culture, (string Pattern, string Separator) dates)
    {
        culture.DateTimeFormat.ShortDatePattern = dates.Pattern;
        culture.DateTimeFormat.DateSeparator = dates.Separator;
    }
}
