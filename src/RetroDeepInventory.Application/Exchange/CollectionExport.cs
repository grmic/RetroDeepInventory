using System.IO.Compression;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Journals;

namespace RetroDeepInventory.Application.Exchange;

internal sealed class CollectionExport(IDatabaseSnapshot database, IAttachmentStore files, IAuditLog audit) : ICollectionExport
{
    public async Task<ExportResult> WriteAsync(
        Stream destination, ExportOptions options, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(options);

        // Dossier temporaire réservé à l'utilisateur. L'archive n'est remise qu'une fois complète.
        var folder = Directory.CreateTempSubdirectory("retrodeep-export-").FullName;
        try
        {
            var snapshot = Path.Combine(folder, "collection.db");
            var (storedNames, excludedRecords) = await database.WriteAsync(snapshot, options, cancellationToken);
            var missing = 0;
            var archivePath = Path.Combine(folder, "archive.zip");
            await using (var archive = await ZipFile.OpenAsync(archivePath, ZipArchiveMode.Create, cancellationToken))
            {
                await archive.CreateEntryFromFileAsync(snapshot, "collection.db", cancellationToken);
                foreach (var name in options.IncludesFiles ? storedNames : [])
                {
                    if (files.FindPath(name) is { } path)
                    {
                        // Photos et PDF sont déjà compressés.
                        await archive.CreateEntryFromFileAsync(
                            path, "fichiers/" + name, CompressionLevel.NoCompression, cancellationToken);
                    }
                    else
                    {
                        missing++;
                    }
                }
            }

            await using var content = File.OpenRead(archivePath);
            if (password is null)
            {
                await content.CopyToAsync(destination, cancellationToken);
            }
            else
            {
                await PasswordProtection.EncryptAsync(content, destination, password, cancellationToken);
            }

            await destination.FlushAsync(cancellationToken);
            audit.Write(options.IsBackup ? AuditAction.BackedUp : AuditAction.CollectionExported);
            return new ExportResult(missing, excludedRecords);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
