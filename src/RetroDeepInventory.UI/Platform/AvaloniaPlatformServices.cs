using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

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
                    Patterns = [.. AttachmentRules.ChoicesFor(kind).Select(extension => "*" + extension)],
                    AppleUniformTypeIdentifiers = kind == AttachmentKind.Photo
                        ? ["public.jpeg", "public.png", "org.webmproject.webp", "public.heic", "public.heif"]
                        : ["public.data"],
                },
            ],
        });
        return [.. files.Select(file => new AttachmentSource(file.Name, file.OpenReadAsync))];
    }

    public Task<AttachmentSource?> PickArchiveAsync() => PickOneAsync("Import_FileType", "*.zip", "*.rdi");

    public Task<AttachmentSource?> PickTableAsync() => PickOneAsync("Table_Csv", "*.csv", "*.txt", "*.tsv");

    public async Task<string?> PickDatabaseAsync() => (await PickFileAsync("Storage_FileType", "*.db"))?.TryGetLocalPath();

    public async Task<string?> PickCertificateAsync() =>
        (await PickFileAsync("Server_CertificateFile", "*.pfx", "*.p12", "*.pem"))?.TryGetLocalPath();

    public Task<AttachmentSource?> PickAccountsAsync() => PickOneAsync("Server_AccountsFile", "*" + IAccountArchive.Extension);

    public async Task<string?> PickNewDatabaseAsync(string suggestedName)
    {
        // L'application refuse un fichier existant : proposer de le remplacer serait trompeur.
        var file = await Screen.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            DefaultExtension = "db",
            ShowOverwritePrompt = false,
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync() =>
        (await Screen.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions())) is [var folder] ? folder.TryGetLocalPath() : null;

    private static async Task<AttachmentSource?> PickOneAsync(string label, params string[] patterns) =>
        await PickFileAsync(label, patterns) is { } file ? new AttachmentSource(file.Name, file.OpenReadAsync) : null;

    private static async Task<IStorageFile?> PickFileAsync(string label, params string[] patterns)
    {
        var files = await Screen.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            FileTypeFilter =
            [
                new FilePickerFileType(Texts.Get(label))
                {
                    Patterns = patterns,
                    AppleUniformTypeIdentifiers = ["public.data"],
                },
            ],
        });
        return files is [var file] ? file : null;
    }

    public async Task<Stream?> CreateFileAsync(string suggestedName)
    {
        var file = await Screen.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            DefaultExtension = Path.GetExtension(suggestedName).TrimStart('.'),
            ShowOverwritePrompt = true,
        });
        return file is null ? null : await file.OpenWriteAsync();
    }

    public Task OpenFileAsync(string path) => Screen.Launcher.LaunchFileInfoAsync(new FileInfo(path));

    public Task OpenPageAsync(Uri address) => Screen.Launcher.LaunchUriAsync(address);
}
