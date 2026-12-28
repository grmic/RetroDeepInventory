using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Updates;

namespace RetroDeepInventory.Online;

/// <summary>Seul module qui utilise Internet.</summary>
public static class OnlineModule
{
    public static IServiceCollection AddOnlineModule(this IServiceCollection services) =>
        services.AddOnlineModule(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });

    /// <param name="services">Services de l'application.</param>
    /// <param name="handler">Transport HTTP, remplacé dans les tests.</param>
    public static IServiceCollection AddOnlineModule(this IServiceCollection services, HttpMessageHandler handler) =>
        services.AddSingleton<IReleaseSource>(_ =>
        {
            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(15),
                MaxResponseContentBufferSize = 1024 * 1024,
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RetroDeepInventory");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return new GitHubReleaseSource(client);
        });
}
