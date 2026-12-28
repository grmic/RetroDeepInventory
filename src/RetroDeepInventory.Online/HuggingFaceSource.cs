using System.Net;
using System.Net.Http.Headers;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Lookup;

namespace RetroDeepInventory.Online;

/// <summary>Télécharge un modèle depuis Hugging Face, qui renvoie vers un de ses serveurs de fichiers.</summary>
internal sealed class HuggingFaceSource(HttpClient client) : IModelSource
{
    private const int MaxRedirects = 3;

    public async Task<Stream> OpenAsync(CatalogModel model, long offset, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        try
        {
            var address = model.Address;
            for (var step = 0; step <= MaxRedirects && IsTrusted(address); step++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, address);
                if (offset > 0)
                {
                    request.Headers.Range = new RangeHeaderValue(offset, null);
                }

                var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.StatusCode == (offset > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK))
                {
                    return await response.Content.ReadAsStreamAsync(cancellationToken);
                }

                using (response)
                {
                    if ((int)response.StatusCode is < 300 or >= 400 || response.Headers.Location is not { } next)
                    {
                        throw new LookupException(
                            response.StatusCode == HttpStatusCode.TooManyRequests ? LookupProblem.TooManyRequests : LookupProblem.UnexpectedAnswer,
                            new HttpRequestException($"Réponse {(int)response.StatusCode}."));
                    }

                    address = new Uri(address, next);
                }
            }
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new LookupException(LookupProblem.Unreachable, exception);
        }

        throw new LookupException(LookupProblem.UnexpectedAnswer);
    }

    private static bool IsTrusted(Uri address) =>
        address.Scheme == "https"
        && (address.Host == "huggingface.co"
            || address.Host.EndsWith(".huggingface.co", StringComparison.Ordinal)
            || address.Host.EndsWith(".hf.co", StringComparison.Ordinal));
}
