using System.Globalization;
using RetroDeepInventory.Application.Localization;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Storage;

/// <summary>Réglages de la page Configuration, gardés sur cet ordinateur.</summary>
public sealed class AppSettings(IPreferences preferences)
{
    private const string LanguageKey = "langue";
    private const string InternetKey = "internet";
    private const string AddressKey = "ia.adresse";
    private const string ModelKey = "ia.modele";
    private const string ModelFolderKey = "ia.dossier";

    private const string BacksUpKey = "sauvegarde.active";
    private const string BackupFrequencyKey = "sauvegarde.frequence";
    private const string BackupCountKey = "sauvegarde.versions";
    private const string BackupFilesKey = "sauvegarde.fichiers";

    private const string ServerPortKey = "serveur.port";
    private const string StartsServerKey = "serveur.auto";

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
        set => preferences.Save(LanguageKey, value ?? string.Empty);
    }

    /// <summary>Internet reste fermé tant que l'utilisateur ne l'a pas autorisé.</summary>
    public bool AllowsInternet
    {
        get => preferences.Find(InternetKey) == "oui";
        set => preferences.Save(InternetKey, value ? "oui" : "non");
    }

    public Uri AiAddress
    {
        get => ParseAddress(preferences.Find(AddressKey)) ?? EmbeddedAddress;
        set => preferences.Save(AddressKey, value.AbsoluteUri);
    }

    public string? AiModel
    {
        get => preferences.Find(ModelKey) is { Length: > 0 } model ? model : null;
        set => preferences.Save(ModelKey, value ?? string.Empty);
    }

    /// <summary>Dossier des modèles de l'IA intégrée, ou <see langword="null"/> pour celui de l'application.</summary>
    public string? ModelFolder
    {
        get => preferences.Find(ModelFolderKey) is { } folder && Path.IsPathFullyQualified(folder) ? folder : null;
        set => preferences.Save(ModelFolderKey, value ?? string.Empty);
    }

    public bool BacksUp
    {
        get => preferences.Find(BacksUpKey) != "non";
        set => preferences.Save(BacksUpKey, value ? "oui" : "non");
    }

    public BackupFrequency BackupFrequency
    {
        get => Enum.TryParse<BackupFrequency>(preferences.Find(BackupFrequencyKey), out var frequency) && Enum.IsDefined(frequency)
            ? frequency
            : BackupFrequency.Daily;
        set => preferences.Save(BackupFrequencyKey, value.ToString());
    }

    /// <summary>Nombre de versions gardées. Les plus anciennes sont supprimées.</summary>
    public int BackupCount
    {
        get => int.TryParse(preferences.Find(BackupCountKey), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            ? Math.Clamp(count, 1, MaxBackupCount)
            : 10;
        set => preferences.Save(BackupCountKey, Math.Clamp(value, 1, MaxBackupCount).ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Les photos peuvent être lourdes : elles ne sont copiées que sur demande.</summary>
    public bool BackupIncludesFiles
    {
        get => preferences.Find(BackupFilesKey) == "oui";
        set => preferences.Save(BackupFilesKey, value ? "oui" : "non");
    }

    /// <summary>Le serveur web démarre avec le logiciel.</summary>
    public bool StartsServer
    {
        get => preferences.Find(StartsServerKey) == "oui";
        set => preferences.Save(StartsServerKey, value ? "oui" : "non");
    }

    /// <summary>Port HTTPS du serveur web.</summary>
    public int ServerPort
    {
        get => int.TryParse(preferences.Find(ServerPortKey), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535
            ? port
            : DefaultServerPort;
        set => preferences.Save(ServerPortKey, value.ToString(CultureInfo.InvariantCulture));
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
