using System.Net;
using System.Text.Json;
using RetroDeepInventory.Application.Updates;

namespace RetroDeepInventory.Online;

/// <summary>Lit la dernière release du dépôt public. N'envoie rien sur l'utilisateur ni sur sa collection.</summary>
internal sealed class GitHubReleaseSource(HttpClient client) : IReleaseSource
{
    private static readonly Uri Latest = new("https://api.github.com/repos/grmic/RetroDeepInventory/releases/latest");

    public Uri DownloadPage { get; } = new("https://github.com/grmic/RetroDeepInventory/releases");

    public async Task<AppVersion?> FindLatestAsync(CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(Latest, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        try
        {
            using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return AppVersion.TryParse(release.RootElement.GetProperty("tag_name").GetString(), out var version)
                ? version
                : throw new HttpRequestException("Étiquette de version illisible.");
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new HttpRequestException("Réponse inattendue.", exception);
        }
    }
}
