using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Files;

/// <summary>Garde les fichiers dans un dossier privé, sous un nom créé par l'application.</summary>
internal sealed class LocalAttachmentStore(string folder) : IAttachmentStore
{
    public async Task<StoredFile> StoreAsync(AttachmentSource source, AttachmentKind kind, CancellationToken cancellationToken)
    {
        // L'extension vient de la liste autorisée, jamais du nom donné.
        var requested = Path.GetExtension(source.FileName);
        var extension = AttachmentRules.ExtensionsFor(kind)
            .FirstOrDefault(allowed => string.Equals(allowed, requested, StringComparison.OrdinalIgnoreCase))
            ?? throw new AttachmentRejectedException(source.FileName, AttachmentProblem.UnsupportedType);

        CreatePrivateFolder();
        var storedName = $"{Guid.CreateVersion7():N}{extension}";
        var path = Path.Combine(folder, storedName);
        try
        {
            var size = await CopyAsync(source, extension, AttachmentRules.MaxSizeFor(kind), path, cancellationToken);
            return new StoredFile(storedName, size);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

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

        CreatePrivateFolder();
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
            ? Path.Combine(folder, storedName)
            : throw new ArgumentException("Nom de fichier interne invalide.", nameof(storedName));

    private void CreatePrivateFolder()
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
