namespace RetroDeepInventory.Application.Web;

public enum WebServerProblem
{
    /// <summary>Personne ne pourrait gérer le serveur, et aucun compte n'a de mot de passe par défaut.</summary>
    NoAdministrator,

    /// <summary>Un autre programme utilise déjà ce port.</summary>
    PortInUse,

    /// <summary>Le système refuse ce port, par exemple un port inférieur à 1024.</summary>
    PortDenied,

    /// <summary>Le certificat installé est illisible.</summary>
    InvalidCertificate,
}

public sealed class WebServerException(WebServerProblem problem, Exception? inner = null) : Exception($"Serveur web : {problem}", inner)
{
    public WebServerProblem Problem => problem;
}

/// <summary>Accès à la collection depuis un navigateur du réseau local, toujours en HTTPS.</summary>
public interface IWebServer
{
    bool IsRunning { get; }

    /// <summary>Adresses à ouvrir dans un navigateur. Vide quand le serveur est arrêté.</summary>
    IReadOnlyList<Uri> Addresses { get; }

    /// <param name="port">Port HTTPS.</param>
    /// <param name="onlyThisComputer">Refuse les autres appareils du réseau.</param>
    /// <param name="cancellationToken">Annulation.</param>
    /// <exception cref="WebServerException">Le serveur ne peut pas démarrer.</exception>
    Task StartAsync(int port, bool onlyThisComputer, CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
