using System.Text.Json;
using System.Text.Json.Serialization;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Accounts;

internal sealed partial class AccountService : IAccountArchive
{
    private const string ArchiveFormat = "RetroDeepInventory.Comptes";
    private const int ArchiveVersion = 1;
    private const int MaxArchiveSize = 4 * 1024 * 1024;
    private const int MaxArchivedAccounts = 1000;

    private static readonly JsonSerializerOptions ArchiveOptions = new()
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken)
    {
        var accounts = await store.ListAsync(cancellationToken);
        return accounts.Count == 0
            ? null
            : JsonSerializer.SerializeToUtf8Bytes(
                new Archive(ArchiveFormat, ArchiveVersion, [.. accounts.Select(account => new ArchivedAccount(
                    account.Name, account.Role, account.PasswordHash, account.MustChangePassword, account.IsDisabled, account.ShowsPersonalData))]),
                ArchiveOptions);
    }

    public async Task ExportAsync(Stream destination, string password, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(await ReadAsync(cancellationToken) ?? throw new InvalidOperationException("Aucun compte."));
        await PasswordProtection.EncryptAsync(content, destination, password, cancellationToken);
    }

    public async Task<AccountImportProblem?> ImportAsync(Stream source, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var buffer = new byte[MaxArchiveSize + 1];
        var size = await source.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        if (size > MaxArchiveSize)
        {
            return AccountImportProblem.Invalid;
        }

        using var content = new MemoryStream(buffer, 0, size);
        using var plain = new MemoryStream();
        if (await PasswordProtection.IsProtectedAsync(content, cancellationToken))
        {
            try
            {
                await PasswordProtection.DecryptAsync(content, plain, password ?? string.Empty, cancellationToken);
            }
            catch (WrongPasswordException)
            {
                return AccountImportProblem.WrongPassword;
            }
        }
        else
        {
            await content.CopyToAsync(plain, cancellationToken);
        }

        if (Parse(plain.ToArray()) is not { } accounts)
        {
            return AccountImportProblem.Invalid;
        }

        if (!accounts.Any(IsActiveAdministrator))
        {
            return AccountImportProblem.NoAdministrator;
        }

        await RunAsync(
            async _ =>
            {
                await store.ReplaceAllAsync(accounts, cancellationToken);
                return null;
            },
            cancellationToken);
        return null;
    }

    /// <summary>Les nouveaux identifiants ferment les connexions ouvertes avec les anciens comptes.</summary>
    private static List<Account>? Parse(byte[] content)
    {
        Archive? archive;
        try
        {
            archive = JsonSerializer.Deserialize<Archive>(content, ArchiveOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        var isValid = archive is { Format: ArchiveFormat, Version: ArchiveVersion, Accounts.Count: > 0 and <= MaxArchivedAccounts }
            && archive.Accounts.All(account => account is not null && ReferenceEntry.IsValidName(account.Name) && PasswordHash.IsValid(account.PasswordHash))
            && archive.Accounts.DistinctBy(account => ReferenceEntry.Normalize(account.Name)).Count() == archive.Accounts.Count;
        return !isValid ? null : [.. archive!.Accounts.Select(account => new Account
        {
            Id = Guid.CreateVersion7(),
            Name = account.Name.Trim(),
            Role = account.Role,
            PasswordHash = account.PasswordHash,
            MustChangePassword = account.MustChangePassword,
            IsDisabled = account.IsDisabled,
            ShowsPersonalData = account.ShowsPersonalData,
            Stamp = Guid.NewGuid(),
        })];
    }

    private sealed record Archive(string Format, int Version, IReadOnlyList<ArchivedAccount> Accounts);

    private sealed record ArchivedAccount(
        string Name, AccountRole Role, string PasswordHash, bool MustChangePassword, bool IsDisabled, bool ShowsPersonalData);
}
