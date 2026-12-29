using System.Text.Json;
using System.Text.Json.Serialization;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Application.Accounts;

internal sealed partial class AccountService : IAccountArchive
{
    private const string ArchiveFormat = "RetroDeepInventory.Comptes";
    private const int ArchiveVersion = 2;
    private const int MaxArchiveSize = 4 * 1024 * 1024;
    private const int MaxArchivedAccounts = 1000;
    private const int MaxArchivedRoles = 1000;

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
        var roles = (await store.ListRolesAsync(cancellationToken)).Where(role => !role.IsAdministration).OrderBy(role => role.Id);
        return accounts.Count == 0
            ? null
            : JsonSerializer.SerializeToUtf8Bytes(
                new Archive(ArchiveFormat, ArchiveVersion, [.. accounts.Select(account => new ArchivedAccount(
                    account.Name, account.Role.Key, account.PasswordHash, account.MustChangePassword, account.IsDisabled, account.ShowsPersonalData))],
                    [.. roles.Select(role => new ArchivedRole(role.Key, role.Name, role.Rights))]),
                ArchiveOptions);
    }

    public async Task ExportAsync(Stream destination, string password, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(await ReadAsync(cancellationToken) ?? throw new InvalidOperationException("Aucun compte."));
        await PasswordProtection.EncryptAsync(content, destination, password, cancellationToken);
        audit.Write(AuditAction.AccountsExported);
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

        if (Parse(plain.ToArray()) is not var (accounts, roles))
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
                await store.ReplaceAllAsync(accounts, roles, cancellationToken);
                audit.Write(AuditAction.AccountsReplaced);
                return null;
            },
            cancellationToken);
        return null;
    }

    /// <summary>Les nouveaux identifiants ferment les connexions ouvertes avec les anciens comptes.</summary>
    private static (List<Account> Accounts, List<AccountRole> Roles)? Parse(byte[] content)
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

        var roles = ReadRoles(archive?.Roles);
        var isValid = roles is not null && archive is { Format: ArchiveFormat, Version: > 0 and <= ArchiveVersion, Accounts.Count: > 0 and <= MaxArchivedAccounts }
            && archive.Accounts.All(account => account is not null && ReferenceEntry.IsValidName(account.Name) && PasswordHash.IsValid(account.PasswordHash)
                && roles.Exists(role => role.Key == account.Role))
            && archive.Accounts.DistinctBy(account => ReferenceEntry.Normalize(account.Name)).Count() == archive.Accounts.Count;
        return !isValid ? null : ([.. archive!.Accounts.Select(account => new Account
        {
            Id = Guid.CreateVersion7(),
            Name = account.Name.Trim(),
            Role = roles!.First(role => role.Key == account.Role),
            PasswordHash = account.PasswordHash,
            MustChangePassword = account.MustChangePassword,
            IsDisabled = account.IsDisabled,
            ShowsPersonalData = account.ShowsPersonalData,
            Stamp = Guid.NewGuid(),
        })], roles!);
    }

    /// <summary>Un fichier de la première version ne connaît que les rôles fournis.</summary>
    private static List<AccountRole>? ReadRoles(IReadOnlyList<ArchivedRole>? archived)
    {
        if (archived is null)
        {
            return [.. AccountRole.BuiltIn];
        }

        if (archived.Count > MaxArchivedRoles || archived.Any(role => role is null))
        {
            return null;
        }

        var roles = archived.Select(role => new AccountRole
        {
            Id = AccountRole.BuiltIn.FirstOrDefault(known => known.Key == role.Id)?.Id ?? (Guid.TryParse(role.Id, out var id) ? id : Guid.Empty),
            Name = role.Name?.Trim(),
            Rights = AccountRole.Complete(role.Rights & AccountRole.Administration.Rights),
        }).ToList();
        var isValid = roles.TrueForAll(role => !role.IsAdministration && role.Id != Guid.Empty
                && (role.Name is null ? AccountRole.BuiltIn.Any(known => known.Id == role.Id) : ReferenceEntry.IsValidName(role.Name)))
            && roles.DistinctBy(role => role.Id).Count() == roles.Count
            && roles.Append(AccountRole.Administration).DistinctBy(role => ReferenceEntry.Normalize(role.Label)).Count() == roles.Count + 1;
        return isValid ? [.. roles, AccountRole.Administration] : null;
    }

    private sealed record Archive(string Format, int Version, IReadOnlyList<ArchivedAccount> Accounts, IReadOnlyList<ArchivedRole>? Roles = null);

    private sealed record ArchivedRole(string Id, string? Name, AccountRights Rights);

    private sealed record ArchivedAccount(
        string Name, string Role, string PasswordHash, bool MustChangePassword, bool IsDisabled, bool ShowsPersonalData);
}
