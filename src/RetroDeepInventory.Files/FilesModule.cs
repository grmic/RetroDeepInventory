using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Files;

public static class FilesModule
{
    /// <param name="services">Services de l'application.</param>
    /// <param name="folder">Dossier de l'application : ses emplacements, et la collection par défaut.</param>
    public static IServiceCollection AddFilesModule(this IServiceCollection services, string folder) =>
        services
            .AddSingleton(new ServerFolder(Path.Combine(folder, "serveur")))
            .AddSingleton<IPreferences>(_ => new LocalPreferences(folder))
            .AddSingleton<ICollectionLocation>(_ => new CollectionLocation(folder))
            .AddSingleton<IModelFiles>(_ => new LocalModelFiles(folder))
            .AddSingleton<IAttachmentStore, LocalAttachmentStore>();
}
