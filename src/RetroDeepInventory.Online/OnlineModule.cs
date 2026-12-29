using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Updates;

namespace RetroDeepInventory.Online;

/// <summary>Seul module qui utilise le réseau.</summary>
public static class OnlineModule
{
    private const int MaxAnswerSize = 4 * 1024 * 1024;

    // Une IA locale doit d'abord charger son modèle, ce qui peut prendre plusieurs minutes.
    private static readonly TimeSpan AiTimeout = TimeSpan.FromMinutes(10);

    public static IServiceCollection AddOnlineModule(this IServiceCollection services) =>
        services.AddOnlineModule(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),

            // Une réponse ne peut pas envoyer la requête vers une autre adresse.
            AllowAutoRedirect = false,
        });

    /// <param name="services">Services de l'application.</param>
    /// <param name="handler">Transport HTTP, remplacé dans les tests.</param>
    public static IServiceCollection AddOnlineModule(this IServiceCollection services, HttpMessageHandler handler) => services
        .AddSingleton<IReleaseSource>(_ =>
        {
            var client = CreateClient(handler, TimeSpan.FromSeconds(15));
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return new GitHubReleaseSource(client);
        })
        .AddSingleton<IWebLookup>(_ => new WikipediaLookup(CreateClient(handler, TimeSpan.FromSeconds(20))))
        .AddSingleton<IWebSearch>(_ => new TavilySearch(CreateClient(handler, TimeSpan.FromSeconds(40))))
        .AddSingleton<IAiEngine>(_ => new ServerEngine(CreateClient(handler, AiTimeout)))
        .AddSingleton<IModelSource>(_ => new HuggingFaceSource(CreateClient(handler, AiTimeout)));

    private static HttpClient CreateClient(HttpMessageHandler handler, TimeSpan timeout)
    {
        var client = new HttpClient(handler, disposeHandler: false) { Timeout = timeout, MaxResponseContentBufferSize = MaxAnswerSize };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("RetroDeepInventory");
        return client;
    }
}
