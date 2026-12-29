using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Data.Sqlite.Accounts;

namespace RetroDeepInventory.Data.Tests;

public sealed class AccountTests : IDisposable
{
    private const string Password = "cassette-bleue-42";
    private static readonly CancellationToken None = CancellationToken.None;
    private readonly TestDatabase _database = new();

    private IAccountService Accounts => _database.Get<IAccountService>();

    private string FilePath => _database.Get<ServerFolder>().Accounts;

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Without_a_server_there_is_no_account_file()
    {
        Assert.Empty(await Accounts.ListAsync(None));
        Assert.False(await Accounts.HasAdministratorAsync(None));
        Assert.Equal(SignInOutcome.Refused, (await Accounts.SignInAsync("admin", Password, None)).Outcome);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task A_password_is_never_stored()
    {
        await AddAsync("Zem", AccountRole.Administration);
        await AddAsync("Invité", AccountRole.Consultation);
        var hashes = (await Accounts.ListAsync(None)).Select(account => account.PasswordHash).ToList();
        Assert.Equal(2, hashes.Distinct().Count());
        Assert.All(hashes, hash => Assert.StartsWith("pbkdf2-sha512$", hash, StringComparison.Ordinal));
        Assert.DoesNotContain(Password, System.Text.Encoding.Latin1.GetString(await File.ReadAllBytesAsync(FilePath, None)), StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
        }
    }

    [Fact]
    public async Task Only_the_right_password_opens_the_account()
    {
        await AddAsync("Zem", AccountRole.Administration, isTemporary: true);
        Assert.Equal(SignInOutcome.Refused, (await Accounts.SignInAsync("Zem", Password + "!", None)).Outcome);
        Assert.Equal(SignInOutcome.Refused, (await Accounts.SignInAsync("Autre", Password, None)).Outcome);
        var opened = await Accounts.SignInAsync(" zem ", Password, None);
        Assert.Equal((SignInOutcome.Success, true), (opened.Outcome, opened.Account!.MustChangePassword));

        Assert.Equal(AccountProblem.SamePassword, await Accounts.SetPasswordAsync(opened.Account.Id, Password, false, None));
        Assert.Null(await Accounts.SetPasswordAsync(opened.Account.Id, "disquette-verte-17", false, None));
        var changed = (await Accounts.SignInAsync("Zem", "disquette-verte-17", None)).Account!;
        Assert.False(changed.MustChangePassword);
        Assert.NotEqual(opened.Account.Stamp, changed.Stamp);
    }

    [Fact]
    public async Task Repeated_failures_block_the_account_for_a_while()
    {
        await AddAsync("Zem", AccountRole.Administration);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(SignInOutcome.Refused, (await Accounts.SignInAsync("Zem", "mauvais-mot-de-passe", None)).Outcome);
        }

        Assert.Equal(SignInOutcome.Blocked, (await Accounts.SignInAsync("Zem", Password, None)).Outcome);
        _database.Clock.Shift = TimeSpan.FromSeconds(61);
        Assert.Equal(SignInOutcome.Success, (await Accounts.SignInAsync("Zem", Password, None)).Outcome);
        Assert.Equal(0, Assert.Single(await Accounts.ListAsync(None)).Failures);
    }

    [Fact]
    public async Task The_last_administrator_stays()
    {
        await AddAsync("Zem", AccountRole.Administration);
        await AddAsync("Invité", AccountRole.Consultation);
        var admin = (await Accounts.ListAsync(None)).Single(account => account.IsAdministrator);
        Assert.Equal(AccountProblem.LastAdministrator, await Accounts.DeleteAsync(admin.Id, None));
        Assert.Equal(AccountProblem.LastAdministrator, await Accounts.SetRoleAsync(admin.Id, AccountRole.Consultation, None));
        Assert.Equal(AccountProblem.LastAdministrator, await Accounts.SetDisabledAsync(admin.Id, true, None));

        var guest = (await Accounts.ListAsync(None)).Single(account => !account.IsAdministrator);
        Assert.False(guest.SeesPersonalData);
        Assert.Null(await Accounts.SetRoleAsync(guest.Id, AccountRole.Administration, None));
        Assert.Null(await Accounts.DeleteAsync(admin.Id, None));
        Assert.True(await Accounts.HasAdministratorAsync(None));
    }

    [Theory]
    [InlineData("", Password, AccountProblem.InvalidName)]
    [InlineData("ZEM", Password, AccountProblem.DuplicateName)]
    [InlineData("Autre", "court", AccountProblem.PasswordLength)]
    [InlineData("Autre", "motdepasse123", AccountProblem.PasswordTooCommon)]
    [InlineData("Collection", "Collection2026", AccountProblem.PasswordTooCommon)]
    public async Task A_weak_account_is_refused(string name, string password, AccountProblem expected)
    {
        await AddAsync("Zem", AccountRole.Administration);
        Assert.Equal(expected, await Accounts.AddAsync(name, AccountRole.Consultation, password, false, None));
    }

    [Fact]
    public void A_generated_password_follows_the_rules() => Assert.Null(PasswordRules.Check(PasswordRules.Generate(), "Zem"));

    [Fact]
    public async Task Roles_are_free_except_administration()
    {
        Assert.Equal(AccountRole.BuiltIn, await Accounts.ListRolesAsync(None));
        Assert.False(File.Exists(FilePath));
        Assert.Null(await Accounts.SaveRoleAsync(null, " Aide ", AccountRights.Fill | AccountRights.Delete, None));
        var role = (await Accounts.ListRolesAsync(None))[2];
        Assert.Equal(("Aide", AccountRights.Fill | AccountRights.Delete | AccountRights.Edit | AccountRights.PersonalData), (role.Name, role.Rights));

        foreach (var name in new[] { "aide", "Administration", "consultation", "Read only" })
        {
            Assert.Equal(AccountProblem.DuplicateName, await Accounts.SaveRoleAsync(null, name, AccountRights.None, None));
        }

        Assert.Equal(AccountProblem.InvalidName, await Accounts.SaveRoleAsync(null, " ", AccountRights.None, None));
        Assert.Equal(AccountProblem.RoleNotFound, await Accounts.SaveRoleAsync(Guid.NewGuid(), "Autre", AccountRights.None, None));
        Assert.Equal(AccountProblem.FixedRole, await Accounts.SaveRoleAsync(AccountRole.Administration.Id, "Chef", AccountRights.None, None));
        Assert.Equal(AccountProblem.FixedRole, await Accounts.DeleteRoleAsync(AccountRole.Administration.Id, None));

        await AddAsync("Lina", role);
        Assert.Equal(AccountProblem.RoleInUse, await Accounts.DeleteRoleAsync(role.Id, None));
        Assert.Null(await Accounts.SaveRoleAsync(role.Id, "Invités", AccountRights.Export, None));
        var account = Assert.Single(await Accounts.ListAsync(None));
        Assert.True(account.Can(AccountRights.Export) && !account.Can(AccountRights.Edit) && !account.SeesPersonalData);
        Assert.Null(await Accounts.SetRoleAsync(account.Id, AccountRole.Consultation, None));
        Assert.Null(await Accounts.DeleteRoleAsync(role.Id, None));
        Assert.Equal(AccountProblem.RoleNotFound, await Accounts.SetRoleAsync(account.Id, role, None));
        Assert.Equal(AccountProblem.RoleNotFound, await Accounts.AddAsync("Autre", role, Password, false, None));

        // Un rôle fourni garde son nom dans les deux langues tant qu'il n'est pas renommé.
        Assert.Null(await Accounts.SaveRoleAsync(AccountRole.Consultation.Id, "Consultation", AccountRights.None, None));
        Assert.Null((await Accounts.ListRolesAsync(None))[0].Name);
        Assert.False(Assert.Single(await Accounts.ListAsync(None)).Can(AccountRights.Export));
    }

    [Fact]
    public async Task Accounts_created_before_the_roles_keep_their_role()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var options = new DbContextOptionsBuilder<AccountDbContext>().UseSqlite($"Data Source={FilePath};Pooling=False").Options;
        await using (var context = new AccountDbContext(options))
        {
            await context.GetService<IMigrator>().MigrateAsync("20261229061834_Accounts", None);
            foreach (var (name, role) in new[] { ("a", 0), ("b", 1), ("c", 2) })
            {
                await context.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "Accounts" ("Id", "Name", "NormalizedName", "PasswordHash", "Role", "Stamp", "Failures", "IsDisabled", "MustChangePassword", "ShowsPersonalData")
                    VALUES ({Guid.NewGuid()}, {name}, {name}, 'x', {role}, {Guid.NewGuid()}, 0, 0, 0, 0)
                    """,
                    None);
            }
        }

        Assert.Equal([AccountRole.Consultation, AccountRole.Administration, AccountRole.ConsultationIa], (await Accounts.ListAsync(None)).Select(account => account.Role));
    }

    private async Task AddAsync(string name, AccountRole role, bool isTemporary = false) =>
        Assert.Null(await Accounts.AddAsync(name, role, Password, isTemporary, None));
}
