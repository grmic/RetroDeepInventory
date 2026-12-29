using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.UI.Platform;

namespace RetroDeepInventory.UI.Configuration;

public sealed record AccountRow(Account Account)
{
    public string Name => Account.Name;

    public string Details => string.Join(" · ", new[]
    {
        AccountLabels.RoleLabel(Account.Role),
        Account is { IsAdministrator: false, ShowsPersonalData: true } ? Texts.Get("Server_SeesPersonalData") : null,
        Account.IsDisabled ? Texts.Get("Web_Disabled") : null,
    }.Where(text => text is not null));
}

/// <summary>Serveur web, ses comptes et son certificat. Tout se fait ici sans mot de passe : l'ordinateur est celui de l'utilisateur.</summary>
public sealed partial class ServerViewModel(
    AppSettings settings, IWebServer server, IAccountService accounts, ICertificateManager certificates, IPlatformServices platform, ILogger logger)
    : ObservableObject
{
    [ObservableProperty]
    private decimal? _port = settings.ServerPort;

    [ObservableProperty]
    private bool _startsWithApp = settings.StartsServer;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddAccountCommand))]
    private string? _newName;

    [ObservableProperty]
    private Choice<AccountRole> _newRole = Roles[0];

    /// <summary>Montré une seule fois, après la création d'un compte ou d'un mot de passe.</summary>
    [ObservableProperty]
    private string? _temporaryPassword;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConsultation))]
    [NotifyCanExecuteChangedFor(nameof(ResetPasswordCommand), nameof(ChangeRoleCommand), nameof(ToggleDisabledCommand), nameof(AskToDeleteCommand), nameof(TogglePersonalDataCommand))]
    private AccountRow? _selected;

    [ObservableProperty]
    private bool _isAskingToDelete;

    [ObservableProperty]
    private string? _certificatePassword;

    [ObservableProperty]
    private string? _certificateMessage;

    public static IReadOnlyList<Choice<AccountRole>> Roles { get; } =
        [.. new[] { AccountRole.Administration, AccountRole.Consultation }.Select(role => new Choice<AccountRole>(role, AccountLabels.RoleLabel(role)))];

    public ObservableCollection<AccountRow> Accounts { get; } = [];

    public bool IsRunning => server.IsRunning;

    public bool IsStopped => !server.IsRunning;

    public string Status => Texts.Get(server.IsRunning ? "Server_Running" : "Server_Stopped");

    public IReadOnlyList<Uri> Addresses => server.Addresses;

    public bool IsConsultation => Selected is { Account.IsAdministrator: false };

    public string Certificate => certificates.Find() switch
    {
        { IsPersonal: true } known => Texts.Format("Server_PersonalCertificate", known.Name, known.ExpiresOn),
        { } known => Texts.Format("Server_OwnCertificate", known.ExpiresOn),
        null => Texts.Get("Server_NoCertificate"),
    };

    public bool HasPersonalCertificate => certificates.Find() is { IsPersonal: true };

    private bool HasSelected => Selected is not null;

    private bool CanAdd => !string.IsNullOrWhiteSpace(NewName);

    /// <summary>Démarre le serveur si l'utilisateur l'a demandé pour chaque ouverture.</summary>
    public async Task InitializeAsync()
    {
        if (settings.StartsServer)
        {
            await StartAsync();
        }
    }

    public Task RefreshAsync() => GuardAsync(LoadAccountsAsync);

    partial void OnPortChanged(decimal? value)
    {
        // Le champ est vide pendant la saisie.
        if (value is { } port)
        {
            settings.ServerPort = (int)port;
        }
    }

    partial void OnStartsWithAppChanged(bool value) => settings.StartsServer = value;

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
        if (Report(await accounts.AddAsync(name, NewRole.Value, password, isTemporary: true)))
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
    private Task ChangeRoleAsync() => ChangeAsync(account =>
        accounts.SetRoleAsync(account.Id, account.IsAdministrator ? AccountRole.Consultation : AccountRole.Administration));

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private Task ToggleDisabledAsync() => ChangeAsync(account => accounts.SetDisabledAsync(account.Id, !account.IsDisabled));

    [RelayCommand(CanExecute = nameof(IsConsultation))]
    private Task TogglePersonalDataAsync() => ChangeAsync(account => accounts.SetPersonalDataAsync(account.Id, !account.ShowsPersonalData));

    [RelayCommand(CanExecute = nameof(HasSelected))]
    private void AskToDelete() => IsAskingToDelete = true;

    [RelayCommand]
    private Task DeleteAsync() => ChangeAsync(account => accounts.DeleteAsync(account.Id));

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
