using System.Security.Cryptography;
using RetroDeepInventory.Application.Ai;

namespace RetroDeepInventory.Files;

/// <summary>Modèles rangés dans un dossier choisi par l'utilisateur, par exemple sur un disque externe.</summary>
internal sealed class LocalModelFiles(string folder) : IModelFiles
{
    private const string Extension = ".gguf";
    private const string PartialSuffix = ".partiel";

    // De la place reste pour la base et ses photos.
    private const long Margin = 1L << 30;

    public string DefaultFolder { get; } = Path.Combine(folder, "modeles");

    public IReadOnlyList<string> List(string folder)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder)
                .Where(IsModel)
                .Select(path => Path.GetFileName(path))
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
        var path = Path.Combine(folder, Path.GetFileName(name));
        return Path.GetFileName(name) == name && IsModel(path) ? path : null;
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
