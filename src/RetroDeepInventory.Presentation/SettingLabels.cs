using System.Globalization;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes des réglages, communs au logiciel et au navigateur.</summary>
public static class SettingLabels
{
    /// <summary>Logiciels d'IA connus. La dernière ligne, sans adresse, en laisse saisir une autre.</summary>
    public static IReadOnlyList<Uri?> Servers { get; } = [AppSettings.EmbeddedAddress, AppSettings.LmStudioAddress, AppSettings.OllamaAddress, null];

    public static string ServerLabel(Uri? address) =>
        address is null ? Texts.Get("Ai_OtherServer")
        : address == AppSettings.EmbeddedAddress ? Texts.Get("Ai_Embedded")
        : address == AppSettings.LmStudioAddress ? "LM Studio"
        : address == AppSettings.OllamaAddress ? "Ollama"
        : address.AbsoluteUri;

    /// <summary>Chaque langue garde son propre nom, pour être retrouvée par qui ne lit pas l'autre.</summary>
    public static string LanguageLabel(string? language) => language switch
    {
        AppLanguage.French => Texts.Get("Settings_French"),
        AppLanguage.English => Texts.Get("Settings_English"),
        _ => Texts.Get("Settings_SystemLanguage"),
    };

    /// <summary>« jour.mois.année, comme 31.12.2026 », pour distinguer sans doute le jour du mois.</summary>
    public static string DateFormatLabel(string? format) => format is null
        ? Texts.Get("Settings_UsualDates")
        : Texts.Format(
            "Settings_DateExample",
            format.Replace("dd", Texts.Get("Settings_DateDay"), StringComparison.Ordinal)
                .Replace("MM", Texts.Get("Settings_DateMonth"), StringComparison.Ordinal)
                .Replace("yyyy", Texts.Get("Settings_DateYear"), StringComparison.Ordinal),
            new DateOnly(2026, 12, 31).ToString(format, CultureInfo.InvariantCulture));

    public static string FrequencyLabel(BackupFrequency frequency) => Texts.Get(frequency switch
    {
        BackupFrequency.Startup => "Backup_Startup",
        BackupFrequency.Hourly => "Backup_Hourly",
        BackupFrequency.Weekly => "Backup_Weekly",
        BackupFrequency.Monthly => "Backup_Monthly",
        _ => "Backup_Daily",
    });
}
