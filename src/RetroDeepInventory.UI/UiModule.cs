using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.UI.Shell;

namespace RetroDeepInventory.UI;

public static class UiModule
{
    public static IServiceCollection AddUiModule(this IServiceCollection services) =>
        services.AddSingleton<MainViewModel>();
}
