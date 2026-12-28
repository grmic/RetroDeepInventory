using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Ai;

namespace RetroDeepInventory.EmbeddedAi;

/// <summary>IA qui tourne dans l'application, sans serveur ni réseau.</summary>
public static class EmbeddedAiModule
{
    public static IServiceCollection AddEmbeddedAiModule(this IServiceCollection services) =>
        services.AddSingleton<IAiEngine, EmbeddedEngine>();
}
