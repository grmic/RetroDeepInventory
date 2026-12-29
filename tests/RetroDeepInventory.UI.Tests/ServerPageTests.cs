using Microsoft.Extensions.Logging.Abstractions;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Configuration;

namespace RetroDeepInventory.UI.Tests;

public sealed class ServerPageTests
{
    private readonly FakeServer _server = new();
    private readonly FakeCertificates _certificates = new();
    private readonly FakePlatform _platform = new();
    private readonly AppSettings _settings = new(new FakePreferences());
    private readonly AccountServices _services = FakeAccounts.CreateService();

    [Fact]
    public async Task The_owner_manages_the_accounts()
    {
        var page = Open();
        Assert.False(page.AddAccountCommand.CanExecute(null));
        page.NewName = "Zem";
        await page.AddAccountCommand.ExecuteAsync(null);
        Assert.Null(page.NewName);
        page.NewName = "zem";
        await page.AddAccountCommand.ExecuteAsync(null);
        Assert.Equal(AccountLabels.Describe(AccountProblem.DuplicateName), page.Message);

        var row = Assert.Single(page.Accounts);
        Assert.True(row.Account is { MustChangePassword: true, IsAdministrator: true });
        page.Selected = row;
        await page.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(AccountLabels.Describe(AccountProblem.LastAdministrator), page.Message);

        (page.NewName, page.NewRole) = ("Visiteur", page.Roles[2]);
        await page.AddAccountCommand.ExecuteAsync(null);
        page.Selected = page.Accounts.Single(account => account.Name == "Visiteur");
        await page.TogglePersonalDataCommand.ExecuteAsync(null);
        Assert.Contains(Texts.Get("Server_SeesPersonalData"), page.Selected!.Details, StringComparison.Ordinal);
        await page.ToggleDisabledCommand.ExecuteAsync(null);
        Assert.True(page.Selected!.Account.IsDisabled);
        await page.ResetPasswordCommand.ExecuteAsync(null);
        Assert.Contains("Visiteur", page.TemporaryPassword, StringComparison.Ordinal);
        await page.ChangeRoleCommand.ExecuteAsync(page.Roles[1]);
        Assert.Equal(AccountRole.ConsultationIa, page.Selected!.Account.Role);
        page.AskToDeleteCommand.Execute(null);
        Assert.True(page.IsAskingToDelete);
        await page.DeleteCommand.ExecuteAsync(null);
        Assert.Equal("Zem", Assert.Single(page.Accounts).Name);
        Assert.Null(page.TemporaryPassword);
    }

    [Fact]
    public async Task Roles_are_created_changed_and_deleted()
    {
        var page = Open();
        await page.RefreshAsync();
        var editor = page.RoleEditor;
        editor.Selected = editor.Roles.Single(row => row.Role.IsAdministration);
        Assert.True(editor is { IsFixed: true, CanEdit: false, CanDelete: false });

        RightRow Row(AccountRights right) => editor.Rights.Single(row => row.Right == right);
        editor.CreateCommand.Execute(null);
        Assert.False(editor.SaveCommand.CanExecute(null));
        editor.Name = "Aide";
        Row(AccountRights.Delete).IsAllowed = true;
        Assert.True(Row(AccountRights.Edit).IsAllowed && Row(AccountRights.PersonalData).IsAllowed);
        Assert.Equal("Aide", editor.Name);
        Row(AccountRights.PersonalData).IsAllowed = false;
        Assert.DoesNotContain(editor.Rights, row => row.IsAllowed);
        Row(AccountRights.Fill).IsAllowed = true;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal((Texts.Get("Role_Saved"), "Aide"), (editor.Message, editor.Selected?.Name));

        (page.NewName, page.NewRole) = ("Lina", page.Roles.Single(role => role.Label == "Aide"));
        await page.AddAccountCommand.ExecuteAsync(null);
        await editor.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(AccountLabels.Describe(AccountProblem.RoleInUse), editor.Message);

        editor.Name = "Aide-soignant";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.StartsWith("Aide-soignant", Assert.Single(page.Accounts).Details, StringComparison.Ordinal);
        page.Selected = page.Accounts[0];
        await page.DeleteCommand.ExecuteAsync(null);
        await editor.DeleteCommand.ExecuteAsync(null);
        Assert.Equal(3, editor.Roles.Count);
    }

    [Fact]
    public async Task The_shown_password_opens_the_site()
    {
        var page = Open();
        page.NewName = "Zem";
        await page.AddAccountCommand.ExecuteAsync(null);
        var password = page.TemporaryPassword!.Split('\n')[0].Split(' ')[^1].Trim();
        Assert.Equal(SignInOutcome.Success, (await _services.Accounts.SignInAsync("Zem", password, CancellationToken.None)).Outcome);
    }

    [Fact]
    public async Task The_server_starts_with_the_application_only_on_request()
    {
        await Open().InitializeAsync();
        Assert.False(_server.IsRunning);

        var page = Open();
        (page.StartsWithApp, page.Port) = (true, 9443);
        page = Open();
        await page.InitializeAsync();
        Assert.True(page.IsRunning);
        Assert.Equal(9443, page.Addresses[0].Port);
        await page.StopCommand.ExecuteAsync(null);
        Assert.True(page.IsStopped);

        _server.Problem = WebServerProblem.PortInUse;
        await page.StartCommand.ExecuteAsync(null);
        Assert.Equal(WebLabels.Describe(WebServerProblem.PortInUse), page.Message);
    }

    [Fact]
    public async Task A_new_certificate_restarts_the_server()
    {
        var page = Open();
        await page.StartCommand.ExecuteAsync(null);
        (_platform.PathToPick, _certificates.Problem) = ("site.pfx", CertificateProblem.Expired);
        await page.InstallCertificateCommand.ExecuteAsync(null);
        Assert.Equal(WebLabels.Describe(CertificateProblem.Expired), page.CertificateMessage);
        Assert.Equal(1, _server.Starts);

        (_certificates.Problem, page.CertificatePassword) = (null, "secret");
        await page.InstallCertificateCommand.ExecuteAsync(null);
        Assert.True(page.HasPersonalCertificate);
        Assert.Null(page.CertificatePassword);
        Assert.Equal(2, _server.Starts);
        await page.RemoveCertificateCommand.ExecuteAsync(null);
        Assert.False(page.HasPersonalCertificate);
        Assert.Equal(3, _server.Starts);
    }

    [Fact]
    public async Task Accounts_are_exported_then_replaced_after_a_confirmation()
    {
        var page = Open();
        page.ArchivePassword = "phrase de passe";
        await page.ExportAccountsCommand.ExecuteAsync(null);
        Assert.Equal(Texts.Get("Web_NoAccount"), page.ArchiveMessage);
        page.NewName = "Zem";
        await page.AddAccountCommand.ExecuteAsync(null);

        page.ArchivePassword = "court";
        await page.ExportAccountsCommand.ExecuteAsync(null);
        Assert.Contains("12", page.ArchiveMessage, StringComparison.Ordinal);
        using var file = new MemoryStream();
        await _services.Archive.ExportAsync(file, "phrase de passe", CancellationToken.None);

        page.NewName = "Lina";
        await page.AddAccountCommand.ExecuteAsync(null);
        _platform.ArchiveToPick = new AttachmentSource("comptes-web.comptes", () => Task.FromResult<Stream>(new MemoryStream(file.ToArray())));
        await page.PickAccountsCommand.ExecuteAsync(null);
        Assert.True(page.IsAskingToImport);
        Assert.Equal(2, page.Accounts.Count);
        await page.ImportAccountsCommand.ExecuteAsync(null);
        Assert.Equal(AccountLabels.Describe(AccountImportProblem.WrongPassword), page.ArchiveMessage);
        page.ArchivePassword = "phrase de passe";
        await page.ImportAccountsCommand.ExecuteAsync(null);
        Assert.False(page.IsAskingToImport);
        Assert.Equal("Zem", Assert.Single(page.Accounts).Name);
    }

    private ServerViewModel Open() => new(_settings, _server, _services.Accounts, _services.Archive, _certificates, _platform, NullLogger.Instance);
}
