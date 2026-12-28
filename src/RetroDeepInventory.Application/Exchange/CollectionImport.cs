using System.IO.Compression;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange;

internal sealed class CollectionImport(IDatabaseImport database, IAttachmentStore files) : ICollectionImport
{
    private const long MaxDatabaseSize = 2L * 1024 * 1024 * 1024;
    private const long MaxTotalSize = 100L * 1024 * 1024 * 1024;
    private const int MaxEntries = 200_000;

    public async Task<VerifiedImport> VerifyAsync(Stream source, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var folder = Directory.CreateTempSubdirectory("retrodeep-import-").FullName;
        try
        {
            var archive = await OpenArchiveAsync(source, password, folder, cancellationToken);
            var untrusted = Path.Combine(folder, "recu.db");
            await ExtractAsync(archive, untrusted, Path.Combine(folder, "fichiers"), cancellationToken);
            var clean = Path.Combine(folder, "verifie.db");
            var items = await database.RebuildAsync(untrusted, clean, cancellationToken);
            CheckValues(items);
            return new VerifiedImport(folder, clean, items);
        }
        catch
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }
    }

    public async Task<int> ReplaceCollectionAsync(VerifiedImport import, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(import);

        // Les fichiers arrivent d'abord, sous leur nom unique : les anciens restent pour la sauvegarde.
        var missing = 0;
        foreach (var attachment in import.Items.SelectMany(item => item.Attachments))
        {
            var path = Path.Combine(import.FilesFolder, attachment.StoredName);
            var isStored = File.Exists(path)
                && await files.TryRestoreAsync(attachment.StoredName, attachment.Kind, () => File.OpenRead(path), cancellationToken);
            missing += isStored ? 0 : 1;
        }

        await database.ReplaceAsync(import.DatabasePath, cancellationToken);
        return missing;
    }

    private static async Task<string> OpenArchiveAsync(
        Stream source, string? password, string folder, CancellationToken cancellationToken)
    {
        var received = Path.Combine(folder, "recu");
        await using (var copy = File.Create(received))
        {
            await CopyLimitedAsync(source, copy, MaxTotalSize, cancellationToken);
        }

        await using var content = File.OpenRead(received);
        if (!await PasswordProtection.IsProtectedAsync(content, cancellationToken))
        {
            return received;
        }

        if (string.IsNullOrEmpty(password))
        {
            throw new ImportRejectedException(ImportProblem.PasswordRequired);
        }

        var archive = Path.Combine(folder, "recu.zip");
        await using var output = File.Create(archive);
        try
        {
            await PasswordProtection.DecryptAsync(content, output, password, cancellationToken);
        }
        catch (WrongPasswordException exception)
        {
            throw new ImportRejectedException(ImportProblem.WrongPassword, null, exception);
        }

        return archive;
    }

    private static async Task ExtractAsync(
        string archivePath, string databasePath, string filesFolder, CancellationToken cancellationToken)
    {
        try
        {
            await using var archive = await ZipFile.OpenReadAsync(archivePath, cancellationToken);
            if (archive.Entries.Count > MaxEntries)
            {
                throw new ImportRejectedException(ImportProblem.TooLarge);
            }

            Directory.CreateDirectory(filesFolder);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var remaining = MaxTotalSize;
            foreach (var entry in archive.Entries)
            {
                // Le chemin vient d'une liste fermée, jamais de l'archive : elle ne peut pas écrire ailleurs.
                var name = entry.FullName.StartsWith("fichiers/", StringComparison.Ordinal) ? entry.FullName["fichiers/".Length..] : null;
                var target = entry.FullName == "collection.db"
                    ? databasePath
                    : AttachmentRules.IsStoredName(name) ? Path.Combine(filesFolder, name!) : null;
                if (target is null || !seen.Add(entry.FullName))
                {
                    throw new ImportRejectedException(ImportProblem.UnsafeContent, "Entrée inattendue dans l'archive.");
                }

                await using var input = await entry.OpenAsync(cancellationToken);
                await using var output = File.Create(target);
                var limit = name is null ? MaxDatabaseSize : Math.Min(remaining, AttachmentRules.MaxSizeFor(AttachmentKind.Document));
                remaining -= await CopyLimitedAsync(input, output, limit, cancellationToken);
            }

            if (!seen.Contains("collection.db"))
            {
                throw new ImportRejectedException(ImportProblem.NotAnExport);
            }
        }
        catch (InvalidDataException exception)
        {
            throw new ImportRejectedException(ImportProblem.NotAnExport, null, exception);
        }
    }

    /// <summary>Compte la taille pendant la copie : celle qu'annonce une archive piégée est fausse.</summary>
    private static async Task<long> CopyLimitedAsync(Stream input, Stream output, long limit, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > limit)
            {
                throw new ImportRejectedException(ImportProblem.TooLarge);
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return total;
    }

    /// <summary>Applique aux données reçues les règles de la saisie.</summary>
    private static void CheckValues(IReadOnlyList<HardwareItem> items)
    {
        foreach (var item in items)
        {
            var problems = HardwareValidator.Validate(HardwareMapper.ToDraft(item));
            var isConsistent = problems.Count == 0
                && Enum.IsDefined(item.Model!.Kind)
                && Enum.IsDefined(item.Working)
                && item.Model.NormalizedKey == HardwareModel.KeyOf(item.Model.Manufacturer, item.Model.Name)
                && item.Attachments.TrueForAll(file => Enum.IsDefined(file.Kind) && AttachmentRules.IsStoredName(file.StoredName));
            if (!isConsistent)
            {
                throw new ImportRejectedException(ImportProblem.UnsafeContent, string.Join(", ", problems));
            }
        }
    }
}
