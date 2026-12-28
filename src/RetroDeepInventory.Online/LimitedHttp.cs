using System.Net;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Traduit les pannes du réseau en un problème que l'écran sait expliquer.</summary>
internal static class LimitedHttp
{
    public static async Task<string> ReadAsync(
        this HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new LookupException(LookupProblem.TooManyRequests);
            }

            return response.IsSuccessStatusCode
                ? await response.Content.ReadAsStringAsync(cancellationToken)
                : throw new LookupException(
                    LookupProblem.UnexpectedAnswer, new HttpRequestException($"Réponse {(int)response.StatusCode}."));
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new LookupException(LookupProblem.Unreachable, exception);
        }
    }
}
