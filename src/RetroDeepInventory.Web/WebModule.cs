using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Web.Ai;

namespace RetroDeepInventory.Web;

public static class WebModule
{
    public static IServiceCollection AddWebModule(this IServiceCollection services) => services
        .AddSingleton<CertificateStore>()
        .AddSingleton<ICertificateManager>(provider => provider.GetRequiredService<CertificateStore>())
        .AddSingleton<ServerCommands>()
        .AddSingleton<AiDesk>()
        .AddSingleton<SettingsDesk>()
        .AddSingleton<IWebServer, WebServer>();
}
