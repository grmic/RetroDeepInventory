using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

public sealed record AccountRow(Account Account)
{
    public string Name => Account.Name;

    public string Details => AccountLabels.Details(Account);
}

/// <summary>Serveur web, ses comptes et son certificat. Tout se fait ici sans mot de passe : l'ordinateur est celui de l'utilisateur.</summary>
public sealed partial class ServerViewModel(
    AppSettings settings, IWebServer server, IAccountService accounts, IAccountArchive archive, ICertificateManager certificates, IPlatformServices platform, ILogger logger)
    : ObservableObject
{
    [ObservableProperty]
    private decimal? _port = settings.ServerPort;

    [ObservableProperty]
    private bool _startsWithApp = settings.StartsServer;

    [ObservableProperty]
    private bool _keepsAwake = settings.KeepsAwake;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddAccountCommand))]
    private string? _newName;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddAccountCommand))]
    private AccountRole? _newRole = AccountRole.Administration;

    /// <summary>Montré une seule fois, après la création d'un compte ou d'un mot de passe.</summary>
    [ObservableProperty]
    private string? _temporaryPassword;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReader))]
    [NotifyCanExecuteChangedFor(nameof(ResetPasswordCommand), nameof(ChangeRoleCommand), nameof(ToggleDisabledCommand), nameof(AskToDeleteCommand), nameof(TogglePersonalDataCommand))]
    private AccountRow? _selected;

    [ObservableProperty]
    private bool _isAskingToDelete;

    [ObservableProperty]
    private string? _archivePassword;

    [ObservableProperty]
    private string? _archiveMessage;

    /// <summary>Fichier choisi, en attente d'un accord : il remplace tous les comptes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAskingToImport))]
    private AttachmentSource? _accountsToImport;

    [ObservableProperty]
    private string? _certificatePassword;

    [ObservableProperty]
    private string? _certificateMessage;

    /// <summary>Rôles à donner, du plus étendu au plus limité.</summary>
    [ObservableProperty]
    private IReadOnlyList<AccountRole> _roles = [.. AccountRole.BuiltIn.Reverse()];

    public RolesViewModel RoleEditor => field ??= new RolesViewModel(accounts, GuardAsync, LoadAccountsAsync);

    public ObservableCollection<AccountRow> Accounts { get; } = [];

    public bool IsRunning => server.IsRunning;

    public bool IsStopped => !server.IsRunning;

    public string Status => Texts.Get(server.IsRunning ? "Server_Running" : "Server_Stopped");

    public IReadOnlyList<Uri> Addresses => server.Addresses;

    public bool IsReader => Selected is { } row && !row.Account.Can(AccountRights.PersonalData);

    public string Certificate => certificates.Find() switch
    {
        { IsPersonal: true } known => Texts.Format("Server_PersonalCertificate", known.Name, known.ExpiresOn),
        { } known => Texts.Format("Server_OwnCertificate", known.ExpiresOn),
        null => Texts.Get("Server_NoCertificate"),
    };

    public bool HasPersonalCertificate => certificates.Find() is { IsPersonal: true };

    public bool IsAskingToImport => AccountsToImport is not null;

    private bool HasSelected => Selected is not null;

    private bool CanAdd => !string.IsNullOrWhiteSpace(NewName) && NewRole is not null;

    /// <summary>Démarre le serveur si l'utilisateur l'a demandé pour chaque ouverture.</summary>
    public async Task InitializeAsync()
    {
        if (settings.StartsServer)
        {
            await StartAsync();
        }
    }

    public Task RefreshAsync()
    {
        Port = settings.ServerPort;
        StartsWithApp = settings.StartsServer;
        KeepsAwake = settings.KeepsAwake;
        return GuardAsync(LoadAccountsAsync);
    }

    partial void OnPortChanged(decimal? value)
    {
        // Le champ est vide pendant la saisie.
        if (value is { } port)
        {
            settings.ServerPort = (int)port;
        }
    }

    partial void OnStartsWithAppChanged(bool value) => settings.StartsServer = value;

    partial void OnKeepsAwakeChanged(bool value) => settings.KeepsAwake = value;

    partial void OnSelectedChanged(AccountRow? value) => IsAskingToDelete = false;

    [RelayCommand]
    private Task StartAsync() => GuardAsync(async () =>
    {
        Message = null;
        await server.StartAsync(settings.ServerPort, onlyThisComputer: false);
    });

    [RelayCommand]
    private Task StopAsync() => GuardAsync(() => server.StopAsync());

    [RelayCommand]
    private Task OpenAddressAsync(Uri address) => platform.OpenPageAsync(address);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAccountAsync() => GuardAsync(async () =>
    {
        var (name, password) = (NewName!.Trim(), PasswordRules.Generate());
        if (Report(await accounts.AddAsync(name, NewRole!, password, isTemporary: true)))
        {
            TemporaryPassword = Texts.Format("Server_TemporaryPassword", name, password);
            NewName = null;
        }

        await LoadAccountsAsync();
    });

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private Task ResetPasswordAsync() => ChangeAsync(async account =>
    {
        var password = PasswordRules.Generate();
        var problem = await accounts.SetPasswordAsync(account.Id, password, isTemporary: true);
        TemporaryPassword = problem is null ? Texts.Format("Server_TemporaryPassword", account.Name, password) : null;
        return problem;
    });

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private Task ChangeRoleAsync(AccountRole role) => ChangeAsync(account => accounts.SetRoleAsync(account.Id, role));

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private Task ToggleDisabledAsync() => ChangeAsync(account => accounts.SetDisabledAsync(account.Id, !account.IsDisabled));

    [RelayCommand(CanExecute = nameof(IsReader))]
    private Task TogglePersonalDataAsync() => ChangeAsync(account => accounts.SetPersonalDataAsync(account.Id, !account.ShowsPersonalData));

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void AskToDelete() => IsAskingToDelete = true;

    [RelayCommand]
    private Task DeleteAsync() => ChangeAsync(account => accounts.DeleteAsync(account.Id));

    [RelayCommand]
    private Task ExportAccountsAsync() => GuardAsync(async () =>
    {
        ArchiveMessage = null;
        if (Accounts.Count == 0)
        {
            ArchiveMessage = Texts.Get("Web_NoAccount");
        }
        else if (ArchivePassword is not { Length: >= PasswordProtection.MinPasswordLength } password)
        {
            ArchiveMessage = Texts.Format("Export_PasswordTooShort", PasswordProtection.MinPasswordLength);
        }
        else if (await platform.CreateFileAsync("comptes-web" + IAccountArchive.Extension) is { } destination)
        {
            await using (destination)
            {
                await archive.ExportAsync(destination, password);
            }

            ArchivePassword = null;
            ArchiveMessage = Texts.Get("Server_AccountsExported");
        }
    });

    [RelayCommand]
    private Task PickAccountsAsync() => GuardAsync(async () =>
    {
        ArchiveMessage = null;
        AccountsToImport = await platform.PickAccountsAsync();
    });

    [RelayCommand]
    private void CancelImport() => AccountsToImport = null;

    [RelayCommand]
    private Task ImportAccountsAsync() => GuardAsync(async () =>
    {
        if (AccountsToImport is not { } file)
        {
            return;
        }

        await using var source = await file.OpenAsync();
        if (await archive.ImportAsync(source, ArchivePassword) is { } problem)
        {
            // Le fichier reste choisi : il suffit de corriger le mot de passe.
            ArchiveMessage = AccountLabels.Describe(problem);
            return;
        }

        (AccountsToImport, ArchivePassword, TemporaryPassword) = (null, null, null);
        ArchiveMessage = Texts.Get("Server_AccountsImported");
        await LoadAccountsAsync();
    });

    [RelayCommand]
    private Task InstallCertificateAsync() => GuardAsync(async () =>
    {
        if (await platform.PickCertificateAsync() is not { } path)
        {
            return;
        }

        var password = CertificatePassword;
        if (await Task.Run(() => certificates.Install(path, password)) is { } problem)
        {
            CertificateMessage = WebLabels.Describe(problem);
            return;
        }

        CertificatePassword = null;
        CertificateMessage = Texts.Get("Server_CertificateInstalled");
        await RestartAsync();
    });

    [RelayCommand]
    private Task RemoveCertificateAsync() => GuardAsync(async () =>
    {
        certificates.RemovePersonal();
        CertificateMessage = null;
        await RestartAsync();
    });

    private async Task RestartAsync()
    {
        if (server.IsRunning)
        {
            await server.StopAsync();
            await server.StartAsync(settings.ServerPort, onlyThisComputer: false);
        }
    }

    private Task ChangeAsync(Func<Account, Task<AccountProblem?>> change) => GuardAsync(async () =>
    {
        TemporaryPassword = null;
        if (Selected is { Account: var account })
        {
            Report(await change(account));
            await LoadAccountsAsync();
        }
    });

    private bool Report(AccountProblem? problem)
    {
        Message = problem is { } reason ? AccountLabels.Describe(reason) : null;
        return problem is null;
    }

    private async Task LoadAccountsAsync()
    {
        var selected = Selected?.Account.Id;
        var known = await accounts.ListAsync();
        Accounts.Clear();
        foreach (var account in known)
        {
            Accounts.Add(new AccountRow(account));
        }

        Selected = Accounts.FirstOrDefault(row => row.Account.Id == selected);
        var (roles, chosen) = (await accounts.ListRolesAsync(), NewRole?.Id);
        Roles = [.. roles.Reverse()];
        NewRole = Roles.FirstOrDefault(role => role.Id == chosen) ?? Roles[0];
        RoleEditor.Show(roles, RoleEditor.Selected?.Role.Id);
    }

    private async Task GuardAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (WebServerException exception)
        {
            LogFailure(logger, exception);
            Message = WebLabels.Describe(exception.Problem);
        }
#pragma warning disable CA1031 // Un serveur qui ne démarre pas ne doit pas fermer l'application.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            Message = Texts.Get("Server_Failed");
        }

        foreach (var name in new[] { nameof(IsRunning), nameof(IsStopped), nameof(Status), nameof(Addresses), nameof(Certificate), nameof(HasPersonalCertificate) })
        {
            OnPropertyChanged(name);
        }
    }

    [LoggerMessage(LogLevel.Error, "Échec du serveur web")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
