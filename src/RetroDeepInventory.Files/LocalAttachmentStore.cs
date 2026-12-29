using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Files;

/// <summary>Garde les fichiers dans un dossier privé, sous un nom créé par l'application.</summary>
internal sealed class LocalAttachmentStore(ICollectionLocation location) : IAttachmentStore
{
    public async Task<StoredFile> StoreAsync(AttachmentSource source, AttachmentKind kind, CancellationToken cancellationToken)
    {
        if (AttachmentRules.IsHeic(source.FileName))
        {
            var photo = await OpenAsync(source, cancellationToken);
            source = new AttachmentSource(Path.ChangeExtension(source.FileName, ".jpg"), () => Task.FromResult(photo));
        }

        // L'extension vient de la liste autorisée, jamais du nom donné.
        var requested = Path.GetExtension(source.FileName);
        var extension = AttachmentRules.ExtensionsFor(kind)
            .FirstOrDefault(allowed => string.Equals(allowed, requested, StringComparison.OrdinalIgnoreCase))
            ?? throw new AttachmentRejectedException(source.FileName, AttachmentProblem.UnsupportedType);

        PrivateFolder.Create(location.Current.Files);
        var storedName = $"{Guid.CreateVersion7():N}{extension}";
        var path = SafePath(storedName);
        try
        {
            var size = await CopyAsync(source, extension, AttachmentRules.MaxSizeFor(kind), path, cancellationToken);
            return new StoredFile(storedName, size, source.FileName);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public Task<Stream> OpenAsync(AttachmentSource source, CancellationToken cancellationToken) =>
        AttachmentRules.IsHeic(source.FileName) ? HeicPhoto.ToJpegAsync(source, cancellationToken) : source.OpenAsync();

    public async Task<bool> TryRestoreAsync(
        string storedName, AttachmentKind kind, Func<Stream> open, CancellationToken cancellationToken)
    {
        var path = SafePath(storedName);
        if (File.Exists(path))
        {
            return true;
        }

        var extension = Path.GetExtension(storedName);
        if (!AttachmentRules.ExtensionsFor(kind).Contains(extension))
        {
            return false;
        }

        PrivateFolder.Create(location.Current.Files);
        try
        {
            var source = new AttachmentSource(storedName, () => Task.FromResult(open()));
            await CopyAsync(source, extension, AttachmentRules.MaxSizeFor(kind), path, cancellationToken);
            return true;
        }
        catch (AttachmentRejectedException)
        {
            File.Delete(path);
            return false;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public string? FindPath(string storedName)
    {
        var path = SafePath(storedName);
        return File.Exists(path) ? path : null;
    }

    public void Delete(string storedName) => File.Delete(SafePath(storedName));

    public Task<int> CopyToAsync(string folder, IEnumerable<string> storedNames, CancellationToken cancellationToken) => Task.Run(
        () =>
        {
            var missing = 0;
            foreach (var name in storedNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.Combine(folder, Path.GetFileName(SafePath(name)));
                if (File.Exists(target))
                {
                    continue;
                }

                if (FindPath(name) is not { } source)
                {
                    missing++;
                    continue;
                }

                // Un nom provisoire évite de garder pour bonne une copie interrompue.
                var partial = target + ".partiel";
                File.Copy(source, partial, overwrite: true);
                File.Move(partial, target);
            }

            return missing;
        },
        cancellationToken);

    private static async Task<long> CopyAsync(
        AttachmentSource source, string extension, long maxSize, string path, CancellationToken cancellationToken)
    {
        await using var input = await source.OpenAsync();
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        var buffer = new byte[81920];

        var read = await input.ReadAtLeastAsync(buffer, FileSignature.Length, throwOnEndOfStream: false, cancellationToken);
        if (read == 0)
        {
            throw new AttachmentRejectedException(source.FileName, AttachmentProblem.Empty);
        }

        if (!FileSignature.Matches(extension, buffer.AsSpan(0, read)))
        {
            throw new AttachmentRejectedException(source.FileName, AttachmentProblem.ContentMismatch);
        }

        // La taille est comptée pendant la copie : celle annoncée par le système peut être fausse.
        long total = 0;
        while (read > 0)
        {
            total += read;
            if (total > maxSize)
            {
                throw new AttachmentRejectedException(source.FileName, AttachmentProblem.TooLarge);
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            read = await input.ReadAsync(buffer, cancellationToken);
        }

        return total;
    }

    /// <summary>Refuse un nom qui sortirait du dossier, par exemple dans une base modifiée à la main.</summary>
    private string SafePath(string storedName) =>
        storedName.Length > 0 && storedName.All(character => char.IsAsciiLetterOrDigit(character) || character == '.')
            && !storedName.StartsWith('.')
            ? Path.Combine(location.Current.Files, storedName)
            : throw new ArgumentException("Nom de fichier interne invalide.", nameof(storedName));
}
