namespace RetroDeepInventory.Application.Updates;

/// <summary>Versions publiées. Interrogé seulement quand l'utilisateur le demande.</summary>
public interface IReleaseSource
{
    /// <summary>Page des versions, à ouvrir dans le navigateur.</summary>
    Uri DownloadPage { get; }

    /// <returns>Dernière version publiée, ou <see langword="null"/> s'il n'y en a pas encore.</returns>
    /// <exception cref="HttpRequestException">Réseau ou service indisponible.</exception>
    Task<AppVersion?> FindLatestAsync(CancellationToken cancellationToken = default);
}
