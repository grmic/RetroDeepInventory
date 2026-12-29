namespace RetroDeepInventory.Application.Web;

public enum CertificateProblem
{
    /// <summary>Fichier illisible, ou mot de passe faux.</summary>
    Unreadable,

    /// <summary>Le certificat sans sa clé privée ne suffit pas à un serveur.</summary>
    NoPrivateKey,
    Expired,
}

/// <param name="IsPersonal">Faux si le logiciel l'a créé.</param>
/// <param name="Name">Nom du site écrit dans le certificat.</param>
/// <param name="ExpiresOn">Dernier jour de validité.</param>
public sealed record CertificateInfo(bool IsPersonal, string Name, DateOnly ExpiresOn);

/// <summary>Certificat HTTPS du serveur. Un changement s'applique au prochain démarrage du serveur.</summary>
public interface ICertificateManager
{
    /// <returns><see langword="null"/> si aucun certificat n'existe encore, ou s'il est illisible.</returns>
    CertificateInfo? Find();

    /// <summary>Copie un certificat .pfx, .p12 ou .pem avec sa clé privée. Le fichier d'origine n'est plus nécessaire ensuite.</summary>
    /// <returns><see langword="null"/> si le certificat est installé.</returns>
    CertificateProblem? Install(string path, string? password);

    /// <summary>Revient au certificat créé par le logiciel.</summary>
    void RemovePersonal();
}
