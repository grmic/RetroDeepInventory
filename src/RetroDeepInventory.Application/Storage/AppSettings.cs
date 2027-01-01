using System.Globalization;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Storage;

/// <summary>Réglages de la page Configuration, gardés sur cet ordinateur.</summary>
/// <param name="preferences">Fichier des réglages.</param>
/// <param name="audit">Garde une trace de chaque changement.</param>
public sealed class AppSettings(IPreferences preferences, IAuditLog? audit = null)
{
    private const string LanguageKey = "langue";
    private const string DateFormatKey = "dates.format";
    private const string InternetKey = "internet";
    private const string AddressKey = "ia.adresse";
    private const string ModelKey = "ia.modele";
    private const string ModelFolderKey = "ia.dossier";
    private const string GraphicsKey = "ia.carte";
    private const string PhotoKey = "ia.photo";

    private const string BacksUpKey = "sauvegarde.active";
    private const string BackupFrequencyKey = "sauvegarde.frequence";
    private const string BackupCountKey = "sauvegarde.versions";
    private const string BackupFilesKey = "sauvegarde.fichiers";

    private const string ServerPortKey = "serveur.port";
    private const string StartsServerKey = "serveur.auto";
    private const string KeepsAwakeKey = "serveur.eveil";

    private const string LogsAccessKey = "journal.acces";
    private const string LogDetailKey = "journal.niveau";
    private const string JournalMonthsKey = "journal.mois";

    public const string WebSearchKeyName = "ia.recherche.cle";

    /// <summary>Début du nom du réglage d'une consigne, et ce que le journal en dit.</summary>
    public const string PromptPrefix = "ia.consigne.";
    public const string KeyChanged = "cle-enregistree";
    public const string KeyRemoved = "cle-supprimee";
    public const string PromptChanged = "modifie";
    public const string PromptRestored = "origine";

    public const int DefaultServerPort = 8443;

    public const int MaxBackupCount = 100;

    /// <summary>IA intégrée au logiciel. Cette adresse ne mène à aucun réseau.</summary>
    public static Uri EmbeddedAddress { get; } = new("integree:modele");

    public static Uri LmStudioAddress { get; } = new("http://localhost:1234/v1");

    public static Uri OllamaAddress { get; } = new("http://localhost:11434/v1");

    /// <summary>Langue choisie, ou <see langword="null"/> pour celle du système. Elle s'applique au lancement.</summary>
    public string? Language
    {
        get => AppLanguage.All.FirstOrDefault(language => language == preferences.Find(LanguageKey));
        set => Save(LanguageKey, value ?? string.Empty, Language ?? string.Empty);
    }

    /// <summary>Format des dates choisi, ou <see langword="null"/> pour celui du système.</summary>
    public string? DateFormat
    {
        get => DateFormats.Known(preferences.Find(DateFormatKey));
        set => Save(DateFormatKey, value ?? string.Empty, DateFormat ?? string.Empty);
    }

    /// <summary>Internet reste fermé tant que l'utilisateur ne l'a pas autorisé.</summary>
    public bool AllowsInternet
    {
        get => preferences.Find(InternetKey) == "oui";
        set => Save(InternetKey, value ? "oui" : "non", AllowsInternet ? "oui" : "non");
    }

    /// <summary>Clé du service de recherche, ou <see langword="null"/>. Le journal ne la contient jamais.</summary>
    public string? WebSearchKey
    {
        get => preferences.Find(WebSearchKeyName) is { Length: > 0 } key ? key : null;
        set
        {
            if (value != WebSearchKey)
            {
                preferences.Save(WebSearchKeyName, value ?? string.Empty);
                audit?.Write(AuditAction.SettingChanged, WebSearchKeyName, value is null ? KeyRemoved : KeyChanged);
            }
        }
    }

    /// <summary>L'IA peut chercher ailleurs que dans Wikipédia.</summary>
    public bool CanSearchWeb => AllowsInternet && WebSearchKey is not null;

    public Uri AiAddress
    {
        get => ParseAddress(preferences.Find(AddressKey)) ?? EmbeddedAddress;
        set => Save(AddressKey, value.AbsoluteUri, AiAddress.AbsoluteUri);
    }

    public string? AiModel
    {
        get => preferences.Find(ModelKey) is { Length: > 0 } model ? model : null;
        set => Save(ModelKey, value ?? string.Empty, AiModel ?? string.Empty);
    }

    /// <summary>Dossier des modèles de l'IA intégrée, ou <see langword="null"/> pour celui de l'application.</summary>
    public string? ModelFolder
    {
        get => preferences.Find(ModelFolderKey) is { } folder && Path.IsPathFullyQualified(folder) ? folder : null;
        set => Save(ModelFolderKey, value ?? string.Empty, ModelFolder ?? string.Empty);
    }

    /// <summary>L'IA intégrée calcule sur la carte graphique, s'il y en a une.</summary>
    public bool UsesGraphicsCard
    {
        get => preferences.Find(GraphicsKey) != "non";
        set => Save(GraphicsKey, value ? "oui" : "non", UsesGraphicsCard ? "oui" : "non");
    }

    /// <summary>« Remplir avec l'IA » montre aussi une photo de la fiche au modèle. Fermé tant que l'utilisateur ne l'a pas choisi.</summary>
    public bool SendsPhoto
    {
        get => preferences.Find(PhotoKey) == "oui";
        set => Save(PhotoKey, value ? "oui" : "non", SendsPhoto ? "oui" : "non");
    }

    /// <summary>Consignes données à l'IA : celles de l'administrateur, ou le texte d'origine.</summary>
    public string PromptOf(AiPrompt prompt) =>
        preferences.Find(KeyOf(prompt)) is { } text && !string.IsNullOrWhiteSpace(text) ? text : AiPrompts.DefaultOf(prompt);

    public bool HasOwnPrompt(AiPrompt prompt) => PromptOf(prompt) != AiPrompts.DefaultOf(prompt);

    /// <summary>Un texte vide ou identique à l'origine rend l'origine, qui suit alors les prochaines versions du logiciel.</summary>
    public void ChangePrompt(AiPrompt prompt, string? text)
    {
        text = text?.ReplaceLineEndings("\n").Trim() ?? string.Empty;
        text = text.Length > AiPrompts.MaxLength ? text[..AiPrompts.MaxLength] : text;
        var isDefault = text.Length == 0 || text == AiPrompts.DefaultOf(prompt);
        if ((isDefault ? AiPrompts.DefaultOf(prompt) : text) == PromptOf(prompt))
        {
            return;
        }

        // Le journal dit qu'une consigne a changé, pas son texte.
        preferences.Save(KeyOf(prompt), isDefault ? string.Empty : text);
        audit?.Write(AuditAction.SettingChanged, KeyOf(prompt), isDefault ? PromptRestored : PromptChanged);
    }

    private static string KeyOf(AiPrompt prompt) => $"{PromptPrefix}{prompt}";

    public bool BacksUp
    {
        get => preferences.Find(BacksUpKey) != "non";
        set => Save(BacksUpKey, value ? "oui" : "non", BacksUp ? "oui" : "non");
    }

    public BackupFrequency BackupFrequency
    {
        get => Enum.TryParse<BackupFrequency>(preferences.Find(BackupFrequencyKey), out var frequency) && Enum.IsDefined(frequency)
            ? frequency
            : BackupFrequency.Daily;
        set => Save(BackupFrequencyKey, value.ToString(), BackupFrequency.ToString());
    }

    /// <summary>Nombre de versions gardées. Les plus anciennes sont supprimées.</summary>
    public int BackupCount
    {
        get => int.TryParse(preferences.Find(BackupCountKey), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            ? Math.Clamp(count, 1, MaxBackupCount)
            : 10;
        set => Save(BackupCountKey, Math.Clamp(value, 1, MaxBackupCount).ToString(CultureInfo.InvariantCulture), BackupCount.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Les photos peuvent être lourdes : elles ne sont copiées que sur demande.</summary>
    public bool BackupIncludesFiles
    {
        get => preferences.Find(BackupFilesKey) == "oui";
        set => Save(BackupFilesKey, value ? "oui" : "non", BackupIncludesFiles ? "oui" : "non");
    }

    /// <summary>Le serveur web démarre avec le logiciel.</summary>
    public bool StartsServer
    {
        get => preferences.Find(StartsServerKey) == "oui";
        set => Save(StartsServerKey, value ? "oui" : "non", StartsServer ? "oui" : "non");
    }

    /// <summary>L'ordinateur ne se met pas en veille tout seul tant que le serveur fonctionne.</summary>
    public bool KeepsAwake
    {
        get => preferences.Find(KeepsAwakeKey) != "non";
        set => Save(KeepsAwakeKey, value ? "oui" : "non", KeepsAwake ? "oui" : "non");
    }

    /// <summary>Port HTTPS du serveur web.</summary>
    public int ServerPort
    {
        get => int.TryParse(preferences.Find(ServerPortKey), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535
            ? port
            : DefaultServerPort;
        set => Save(ServerPortKey, value.ToString(CultureInfo.InvariantCulture), ServerPort.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Note chaque demande reçue par le serveur web.</summary>
    public bool LogsAccess
    {
        get => preferences.Find(LogsAccessKey) == "oui";
        set => Save(LogsAccessKey, value ? "oui" : "non", LogsAccess ? "oui" : "non");
    }

    public LogDetail LogDetail
    {
        get => Enum.TryParse<LogDetail>(preferences.Find(LogDetailKey), out var detail) && Enum.IsDefined(detail) ? detail : LogDetail.Warnings;
        set => Save(LogDetailKey, value.ToString(), LogDetail.ToString());
    }

    /// <summary>Durées proposées pour garder les journaux, en mois. Zéro les garde toujours.</summary>
    public static IReadOnlyList<int> JournalDurations { get; } = [1, 3, 12, 0];

    public int JournalMonths
    {
        get => int.TryParse(preferences.Find(JournalMonthsKey), NumberStyles.None, CultureInfo.InvariantCulture, out var months) && JournalDurations.Contains(months)
            ? months
            : 12;
        set => Save(JournalMonthsKey, value.ToString(CultureInfo.InvariantCulture), JournalMonths.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Confirmer le choix actuel, même par défaut, n'est pas un changement.</summary>
    private void Save(string key, string value, string current)
    {
        if (current != value)
        {
            preferences.Save(key, value);
            audit?.Write(AuditAction.SettingChanged, key, value);
        }
    }

    public AiServer? Ai => AiModel is { } model ? new AiServer(AiAddress, model) : null;

    /// <returns><see langword="null"/> si le texte n'est pas une adresse http ou https sans mot de passe.</returns>
    public static Uri? ParseAddress(string? text) =>
        Uri.TryCreate(text?.Trim().TrimEnd('/'), UriKind.Absolute, out var address)
        && address.Scheme is "http" or "https"
        && address is { UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 }
            ? address
            : null;
}
