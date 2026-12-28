using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.UI.Localization;

namespace RetroDeepInventory.UI.Platform;

internal sealed class AvaloniaPlatformServices : IPlatformServices
{
    private static TopLevel Screen => Avalonia.Application.Current?.ApplicationLifetime switch
    {
        IClassicDesktopStyleApplicationLifetime { MainWindow: { } window } => window,
        ISingleViewApplicationLifetime { MainView: { } view } when TopLevel.GetTopLevel(view) is { } root => root,
        _ => throw new InvalidOperationException("Aucun écran n'est ouvert."),
    };

    public async Task<IReadOnlyList<AttachmentSource>> PickFilesAsync(AttachmentKind kind)
    {
        var label = Texts.Get(kind == AttachmentKind.Photo ? "Hardware_Photos" : "Hardware_Documents");
        var files = await Screen.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = label,
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType(label)
                {
                    Patterns = [.. AttachmentRules.ExtensionsFor(kind).Select(extension => "*" + extension)],
                    AppleUniformTypeIdentifiers = kind == AttachmentKind.Photo
                        ? ["public.jpeg", "public.png", "org.webmproject.webp"]
                        : ["public.data"],
                },
            ],
        });
        return [.. files.Select(file => new AttachmentSource(file.Name, file.OpenReadAsync))];
    }

    public Task OpenFileAsync(string path) => Screen.Launcher.LaunchFileInfoAsync(new FileInfo(path));

    public Task OpenPageAsync(Uri address) => Screen.Launcher.LaunchUriAsync(address);
}
