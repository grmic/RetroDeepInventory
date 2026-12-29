using System.Globalization;
using RetroDeepInventory.Application.Ai;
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

    /// <summary>Dit qui a calculé la dernière réponse de l'IA intégrée.</summary>
    public static string PlacementLabel(ModelPlacement? placement) => placement switch
    {
        null => Texts.Get("Models_NoPlacement"),
        { Card: null } => Texts.Format("Models_OnProcessor", placement.Model),
        _ when placement.Layers >= placement.AllLayers => Texts.Format("Models_OnCard", placement.Model, placement.Card),
        _ => Texts.Format("Models_OnBoth", placement.Model, placement.Card, placement.Layers, placement.AllLayers),
    };

    public static string PromptLabel(AiPrompt prompt) => Texts.Get(prompt switch
    {
        AiPrompt.Topic => "Prompts_Topic",
        AiPrompt.Keywords => "Prompts_Keywords",
        AiPrompt.Web => "Prompts_Web",
        AiPrompt.Fill => "Prompts_Fill",
        AiPrompt.Search => "Prompts_Search",
        _ => "Prompts_Answer",
    });

    public static string PromptStatus(bool isOwn) => Texts.Get(isOwn ? "Prompts_Changed" : "Prompts_Original");

    /// <summary>Dit quels mots entre accolades garder dans ce texte.</summary>
    public static string PromptNote(AiPrompt prompt) => AiPrompts.MarksOf(prompt) is { Count: > 0 } marks
        ? Texts.Format("Prompts_Marks", string.Join(", ", marks))
        : Texts.Get("Prompts_NoMark");

    public static string FrequencyLabel(BackupFrequency frequency) => Texts.Get(frequency switch
    {
        BackupFrequency.Startup => "Backup_Startup",
        BackupFrequency.Hourly => "Backup_Hourly",
        BackupFrequency.Weekly => "Backup_Weekly",
        BackupFrequency.Monthly => "Backup_Monthly",
        _ => "Backup_Daily",
    });
}
