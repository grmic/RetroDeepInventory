using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Attachments;

namespace RetroDeepInventory.Files;

public static class FilesModule
{
    /// <param name="services">Services de l'application.</param>
    /// <param name="folder">Dossier où garder les photos et les documents.</param>
    public static IServiceCollection AddFilesModule(this IServiceCollection services, string folder) =>
        services.AddSingleton<IAttachmentStore>(new LocalAttachmentStore(folder));
}
