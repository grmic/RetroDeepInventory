using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application;

public static class ApplicationModule
{
    public static IServiceCollection AddApplicationModule(this IServiceCollection services) => services
        .AddReferenceList(name => new Family(name))
        .AddReferenceList(name => new Category(name));

    private static IServiceCollection AddReferenceList<T>(this IServiceCollection services, Func<string, T> create)
        where T : ReferenceEntry =>
        services.AddSingleton<IReferenceListService<T>>(provider =>
            new ReferenceListService<T>(provider.GetRequiredService<IReferenceListStore<T>>(), create));
}
