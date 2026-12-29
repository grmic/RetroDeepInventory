using System.Text;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class AutomaticBackupTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];
    private readonly TestDatabase _database = new();

    private IAutomaticBackup Backup => _database.Get<IAutomaticBackup>();

    private ICollectionManager Manager => _database.Get<ICollectionManager>();

    private AppSettings Settings => _database.Get<AppSettings>();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync()
    {
        await Manager.StartAsync(None);
        await AddAsync("Amiga 500", new AttachmentSource("face.png", () => Task.FromResult<Stream>(new MemoryStream(Png))));
    }

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(BackupFrequency.Startup, 0)]
    [InlineData(BackupFrequency.Hourly, 1)]
    [InlineData(BackupFrequency.Daily, 24)]
    [InlineData(BackupFrequency.Weekly, 7 * 24)]
    [InlineData(BackupFrequency.Monthly, 31 * 24)]
    public async Task A_backup_waits_for_its_delay(BackupFrequency frequency, int hours)
    {
        Settings.BackupFrequency = frequency;
        Assert.True(await Backup.RunIfDueAsync(false, None));
        Assert.False(await Backup.RunIfDueAsync(false, None));

        _database.Clock.Shift = TimeSpan.FromHours(hours) + TimeSpan.FromSeconds(2);
        TouchDatabase();
        Assert.True(await Backup.RunIfDueAsync(true, None));

        Settings.BacksUp = false;
        _database.Clock.Shift = TimeSpan.FromDays(400);
        TouchDatabase();
        Assert.False(await Backup.RunIfDueAsync(true, None));
    }

    [Fact]
    public async Task Web_accounts_are_backed_up_apart_and_come_back()
    {
        const string password = "cassette-bleue-42";
        var accounts = _database.Get<IAccountService>();
        var archive = _database.Get<IAccountArchive>();
        await Backup.RunAsync(None);
        string[] Copies() => [.. Directory.GetFiles(Manager.Paths.Backups, "*.comptes").Order()];
        Assert.Empty(Copies());

        await accounts.AddAsync("Zem", AccountRole.Administration, password, false, None);
        await accounts.AddAsync("Visiteur", AccountRole.Consultation, password, true, None);
        Settings.BackupCount = 2;
        for (var day = 1; day <= 4; day++)
        {
            _database.Clock.Shift = TimeSpan.FromDays(day);
            var visitor = (await accounts.ListAsync(None)).Single(account => !account.IsAdministrator);
            if (day < 4)
            {
                await accounts.SetPersonalDataAsync(visitor.Id, !visitor.ShowsPersonalData, None);
            }

            Assert.Equal(day < 4, await Backup.RunIfDueAsync(true, None));
        }

        var copies = Copies();
        Assert.Equal(2, copies.Length);
        var text = await File.ReadAllTextAsync(copies[^1], None);
        Assert.DoesNotContain(password, text, StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(copies[^1]));
        }

        var before = await accounts.ListAsync(None);
        await accounts.DeleteAsync(before.Single(account => !account.IsAdministrator).Id, None);
        await using (var source = File.OpenRead(copies[^1]))
        {
            Assert.Null(await archive.ImportAsync(source, null, None));
        }

        var after = await accounts.ListAsync(None);
        Assert.Equal(before.Select(account => (account.Name, account.Role, account.ShowsPersonalData, account.MustChangePassword)),
            after.Select(account => (account.Name, account.Role, account.ShowsPersonalData, account.MustChangePassword)));
        Assert.Empty(before.Select(account => account.Id).Intersect(after.Select(account => account.Id)));
        Assert.Equal(SignInOutcome.Success, (await accounts.SignInAsync("zem", password, None)).Outcome);
    }

    [Fact]
    public async Task An_account_export_is_encrypted_and_checked_before_use()
    {
        const string password = "cassette-bleue-42";
        var accounts = _database.Get<IAccountService>();
        var archive = _database.Get<IAccountArchive>();
        await accounts.AddAsync("Zem", AccountRole.Administration, password, false, None);
        Assert.Null(await accounts.SaveRoleAsync(null, "Famille", AccountRights.Edit, None));
        var family = (await accounts.ListRolesAsync(None)).Single(role => role.Label == "Famille");
        await accounts.AddAsync("Lina", family, password, false, None);
        using var file = new MemoryStream();
        await archive.ExportAsync(file, "phrase de passe", None);
        Assert.DoesNotContain("Zem", Encoding.UTF8.GetString(file.ToArray()), StringComparison.Ordinal);

        async Task<AccountImportProblem?> ImportAsync(byte[] content, string? secret = null) =>
            await archive.ImportAsync(new MemoryStream(content), secret, None);
        var plain = Encoding.UTF8.GetString((await archive.ReadAsync(None))!);
        var known = (await accounts.ListAsync(None))[0].Id;
        Assert.Equal(AccountImportProblem.WrongPassword, await ImportAsync(file.ToArray()));
        Assert.Equal(AccountImportProblem.WrongPassword, await ImportAsync(file.ToArray(), "autre phrase"));
        Assert.Equal(AccountImportProblem.WrongPassword, await ImportAsync(file.ToArray()[..^3], "phrase de passe"));
        Assert.Equal(AccountImportProblem.NoAdministrator, await ImportAsync(Encoding.UTF8.GetBytes(plain.Replace("Administration", "Consultation", StringComparison.Ordinal))));
        foreach (var bad in new[]
        {
            string.Empty, "null", "{}", "[1]", new string('[', 100_000), plain.Replace("\"Administration\"", "7", StringComparison.Ordinal),
            plain.Replace("pbkdf2-sha512$300000", "pbkdf2-sha512$900000000", StringComparison.Ordinal),
            plain.Replace("\"Version\": 2", "\"Version\": 3", StringComparison.Ordinal), plain.Replace("\"Zem\"", "null", StringComparison.Ordinal),
            new string(' ', 5_000_000) + plain,
            plain.Replace("\"Famille\"", "\"administration\"", StringComparison.Ordinal), plain.Replace("\"Famille\"", "null", StringComparison.Ordinal),
            plain.Replace($"\"Role\": \"{family.Id}\"", $"\"Role\": \"{Guid.Empty}\"", StringComparison.Ordinal),
            plain.Replace("Edit, PersonalData", "Tout", StringComparison.Ordinal),
        })
        {
            Assert.Equal(AccountImportProblem.Invalid, await ImportAsync(Encoding.UTF8.GetBytes(bad)));
        }

        Assert.Equal(known, (await accounts.ListAsync(None))[0].Id);
        await accounts.SaveRoleAsync(family.Id, "Famille", AccountRights.None, None);
        Assert.Null(await ImportAsync(file.ToArray(), "phrase de passe"));
        Assert.Equal(family, (await accounts.ListAsync(None)).Single(account => account.Name == "Lina").Role);

        // Un fichier d'avant les rôles modifiables.
        var old = System.Text.Json.Nodes.JsonNode.Parse(plain)!.AsObject();
        old.Remove("Roles");
        old["Version"] = 1;
        old["Accounts"]!.AsArray().Single(account => (string?)account!["Name"] == "Lina")!["Role"] = "ConsultationIa";
        Assert.Null(await ImportAsync(Encoding.UTF8.GetBytes(old.ToJsonString())));
        Assert.Equal(["Lecteur et utilisateur IA", "Administration"], (await accounts.ListAsync(None)).Select(account => account.Role.Label));
        Assert.Equal(3, (await accounts.ListRolesAsync(None)).Count);
    }

    [Fact]
    public async Task An_unchanged_collection_is_not_copied_again()
    {
        _database.Clock.Shift = TimeSpan.FromHours(1);
        Assert.True(await Backup.RunIfDueAsync(true, None));
        _database.Clock.Shift = TimeSpan.FromDays(9);
        Assert.False(await Backup.RunIfDueAsync(true, None));
    }

    [Fact]
    public async Task Only_extra_automatic_versions_of_this_collection_are_deleted()
    {
        Manager.MoveBackups(Path.Combine(_database.Folder, "copies"));
        var folder = Manager.Paths.Backups;
        await _database.Get<IDatabaseImport>().BackUpAsync(None);
        await File.WriteAllTextAsync(Path.Combine(folder, "collection.auto-notes.zip"), "à moi", None);
        await Backup.RunAsync(None);
        var other = Path.Combine(folder, "collection.auto-00000000.20200101-000000.zip");
        File.Copy(Assert.Single(Directory.GetFiles(folder, "*.auto-????????.*.zip")), other);

        Settings.BackupCount = 2;
        for (var hour = 1; hour <= 3; hour++)
        {
            _database.Clock.Shift = TimeSpan.FromHours(hour);
            await Backup.RunAsync(None);
        }

        Assert.True(File.Exists(other));
        Assert.True(File.Exists(Path.Combine(folder, "collection.auto-notes.zip")));
        Assert.Single(Directory.GetFiles(folder, "*.sauvegarde.db"));
        Assert.Equal(5, Directory.GetFiles(folder).Length);
        Assert.InRange(Backup.FindLast()!.Value, DateTime.Now.AddHours(2.9), DateTime.Now.AddHours(3.1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_version_restores_the_collection(bool includesFiles)
    {
        Settings.BackupIncludesFiles = includesFiles;
        await Backup.RunAsync(None);
        var version = Assert.Single(Directory.GetFiles(Manager.Paths.Backups, "*.auto-*.zip"));
        await AddAsync("Ajoutée après", null);
        if (includesFiles)
        {
            // La copie complète répare aussi la perte des photos.
            Directory.Delete(Manager.Paths.Files, recursive: true);
        }

        var import = _database.Get<ICollectionImport>();
        await using var content = File.OpenRead(version);
        using var verified = await import.VerifyAsync(content, null, None);
        Assert.Equal(0, await import.ReplaceCollectionAsync(verified, None));

        var item = Assert.Single(await Hardware.SearchAsync(HardwareKind.Machine, null, None));
        var photo = Assert.Single((await Hardware.GetAsync(item.Id, None))!.Attachments);
        Assert.Equal(Png, await File.ReadAllBytesAsync((await Hardware.FindAttachmentPathAsync(item.Id, photo.Id, None))!, None));
    }

    [Fact]
    public void Unreadable_settings_fall_back_to_safe_values()
    {
        var preferences = _database.Get<IPreferences>();
        Assert.Equal((true, BackupFrequency.Daily, 10, false),
            (Settings.BacksUp, Settings.BackupFrequency, Settings.BackupCount, Settings.BackupIncludesFiles));
        preferences.Save("sauvegarde.versions", "0");
        preferences.Save("sauvegarde.frequence", "42");
        Assert.Equal((BackupFrequency.Daily, 1), (Settings.BackupFrequency, Settings.BackupCount));
    }

    private void TouchDatabase() => File.SetLastWriteTime(Manager.Paths.Database, _database.Clock.GetLocalNow().DateTime);

    private async Task AddAsync(string name, AttachmentSource? photo)
    {
        var result = await Hardware.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Machine,
                Name = name,
                Attachments = photo is null ? [] : [new(Guid.NewGuid(), AttachmentKind.Photo, "face.png", true, null, photo)],
            },
            true,
            None);
        Assert.NotNull(result.Id);
    }
}
