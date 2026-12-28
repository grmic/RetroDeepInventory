using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Application.Storage;

/// <summary>Réglages de la page Configuration, gardés sur cet ordinateur.</summary>
public sealed class AppSettings(IPreferences preferences)
{
    private const string InternetKey = "internet";
    private const string AddressKey = "ia.adresse";
    private const string ModelKey = "ia.modele";
    private const string ModelFolderKey = "ia.dossier";

    /// <summary>IA intégrée au logiciel. Cette adresse ne mène à aucun réseau.</summary>
    public static Uri EmbeddedAddress { get; } = new("integree:modele");

    public static Uri LmStudioAddress { get; } = new("http://localhost:1234/v1");

    public static Uri OllamaAddress { get; } = new("http://localhost:11434/v1");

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

    public AiServer? Ai => AiModel is { } model ? new AiServer(AiAddress, model) : null;

    /// <returns><see langword="null"/> si le texte n'est pas une adresse http ou https sans mot de passe.</returns>
    public static Uri? ParseAddress(string? text) =>
        Uri.TryCreate(text?.Trim().TrimEnd('/'), UriKind.Absolute, out var address)
        && address.Scheme is "http" or "https"
        && address is { UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 }
            ? address
            : null;
}
