using System.Security.Cryptography;
using System.Text.RegularExpressions;
using RetroDeepInventory.Application.Ai;

namespace RetroDeepInventory.Files;

/// <summary>Modèles rangés dans un dossier choisi par l'utilisateur, par exemple sur un disque externe.</summary>
internal sealed partial class LocalModelFiles(string folder) : IModelFiles
{
    private const string Extension = ".gguf";
    private const string PartialSuffix = ".partiel";

    // De la place reste pour la base et ses photos.
    private const long Margin = 1L << 30;

    // Le dossier peut être choisi par erreur, comme un disque entier : la page ne doit pas se figer.
    private const int MaxFolders = 5_000;

    public string DefaultFolder { get; } = Path.Combine(folder, "modeles");

    public IReadOnlyList<string> List(string folder)
    {
        try
        {
            return [.. FoldersOf(folder)
                .SelectMany(path => Directory.EnumerateFiles(path, "*", new EnumerationOptions()))
                .Where(path => !Companion().IsMatch(Path.GetFileName(path)) && IsModel(path))
                .Select(path => Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Un disque débranché rend seulement l'IA indisponible.
            return [];
        }
    }

    public string? Find(string folder, string name)
    {
        // Le nom vient des réglages : il ne doit pas sortir du dossier.
        if (Path.IsPathRooted(name) || name.Split('/', '\\').Any(part => part is "" or "." or ".."))
        {
            return null;
        }

        var path = Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));
        return IsModel(path) ? path : null;
    }

    public async Task SaveAsync(
        string folder, CatalogModel model, IModelSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(source);
        var path = Path.Combine(folder, model.FileName);
        var partial = path + PartialSuffix;
        try
        {
            PrivateFolder.Create(folder);
            var file = new FileStream(partial, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            await using (file.ConfigureAwait(false))
            {
                if (file.Length > model.Size)
                {
                    file.SetLength(0);
                }

                if (new DriveInfo(Path.GetFullPath(folder)).AvailableFreeSpace < model.Size - file.Length + Margin)
                {
                    throw new ModelException(ModelProblem.NotEnoughSpace);
                }

                if (file.Length < model.Size)
                {
                    await DownloadAsync(file, model, source, progress, cancellationToken).ConfigureAwait(false);
                }

                file.Position = 0;
                var hash = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
                if (!Convert.ToHexString(hash).Equals(model.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    file.SetLength(0);
                    throw new ModelException(ModelProblem.Corrupted);
                }
            }

            File.Move(partial, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModelException(ModelProblem.FolderUnusable, exception);
        }
    }

    /// <summary>Partie « image » ou accélérateur d'un modèle, ou suite d'un modèle en plusieurs fichiers : inutilisables seules.</summary>
    [GeneratedRegex(@"^(mmproj|mtp)-|-(?!00001-)\d{5}-of-\d{5}\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Companion();

    /// <returns>Le dossier et ses sous-dossiers, les plus proches d'abord. Un lien vers un dossier peut tourner en rond : il n'est pas suivi.</returns>
    private static List<string> FoldersOf(string root)
    {
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
        List<string> folders = [root];
        for (var index = 0; index < folders.Count && folders.Count < MaxFolders; index++)
        {
            folders.AddRange(Directory.EnumerateDirectories(folders[index], "*", options).Take(MaxFolders - folders.Count));
        }

        return folders;
    }

    private static async Task DownloadAsync(
        FileStream file, CatalogModel model, IModelSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var received = file.Seek(0, SeekOrigin.End);
        var content = await source.OpenAsync(model, received, cancellationToken).ConfigureAwait(false);
        await using (content.ConfigureAwait(false))
        {
            var buffer = new byte[1 << 20];
            var shown = -1;
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                received += read;
                if (received > model.Size)
                {
                    file.SetLength(0);
                    throw new ModelException(ModelProblem.Corrupted);
                }

                await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                var percent = (int)(100 * received / model.Size);
                if (percent != shown)
                {
                    shown = percent;
                    progress?.Report(percent);
                }
            }
        }
    }

    private static bool IsModel(string path)
    {
        try
        {
            if (!path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            {
                return false;
            }

            using var file = File.OpenRead(path);
            Span<byte> start = stackalloc byte[4];
            return file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.SequenceEqual("GGUF"u8);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
