using System.Globalization;
using System.Runtime.InteropServices;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web;

/// <summary>Le terminal. Un mot de passe y est demandé sans être affiché, jamais donné en argument : la commande resterait dans l'historique.</summary>
public interface ITerminal
{
    void Write(string line);

    void WriteError(string line);

    /// <returns><see langword="null"/> si l'entrée est terminée.</returns>
    string? ReadSecret(string label);
}

/// <summary>Commandes « serveur » et « utilisateur », aussi comprises en anglais.</summary>
public sealed class ServerCommands(ICollectionManager collection, IAccountService accounts, IWebServer server, AppSettings settings, IAutomaticBackup backup)
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int WrongUsage = 2;
    private static readonly TimeSpan BackupCheckInterval = TimeSpan.FromMinutes(5);

    public static bool Handles(string[] arguments) =>
        arguments is ["serveur" or "server" or "utilisateur" or "user" or "aide" or "help" or "--help" or "-h", ..];

    /// <returns>Code de sortie du programme.</returns>
    public async Task<int> RunAsync(string[] arguments, ITerminal terminal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        try
        {
            return arguments switch
            {
                ["serveur" or "server", .. var options] => await ServeAsync(options, terminal, cancellationToken),
                ["utilisateur" or "user", "liste" or "list"] => await ListAsync(terminal, cancellationToken),
                ["utilisateur" or "user", "roles"] => await ListRolesAsync(terminal, cancellationToken),
                ["utilisateur" or "user", "ajouter" or "add", var name, "--role", var role] => await AddAsync(name, role, terminal, cancellationToken),
                ["utilisateur" or "user", "mot-de-passe" or "password", var name] => await ChangePasswordAsync(name, terminal, cancellationToken),
                ["utilisateur" or "user", "supprimer" or "delete", var name] => await DeleteAsync(name, terminal, cancellationToken),
                ["aide" or "help" or "--help" or "-h"] => ShowHelp(terminal, Success),
                _ => ShowHelp(terminal, WrongUsage),
            };
        }
        catch (WebServerException exception)
        {
            terminal.WriteError(WebLabels.Describe(exception.Problem));
            if (exception.Problem == WebServerProblem.NoAdministrator)
            {
                terminal.WriteError(Texts.Get("Web_AddAdministratorHint"));
            }

            return Failure;
        }
        catch (CollectionFileException exception)
        {
            terminal.WriteError(Texts.Format("Web_CollectionMissing", exception.FilePath));
            return Failure;
        }
    }

    private static int ShowHelp(ITerminal terminal, int code)
    {
        terminal.Write(Texts.Get("Web_CommandHelp"));
        return code;
    }

    private async Task<int> ServeAsync(string[] options, ITerminal terminal, CancellationToken cancellationToken)
    {
        var port = settings.ServerPort;
        var onlyThisComputer = false;
        for (var index = 0; index < options.Length; index++)
        {
            if (options[index] == "--local")
            {
                onlyThisComputer = true;
            }
            else if (options[index] == "--port" && index + 1 < options.Length
                && int.TryParse(options[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is > 0 and <= 65535)
            {
                index++;
            }
            else
            {
                return ShowHelp(terminal, WrongUsage);
            }
        }

        await collection.StartAsync(cancellationToken);
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Stop(PosixSignalContext signal)
        {
            signal.Cancel = true;
            stop.TrySetResult();
        }

        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        using var cancelled = cancellationToken.Register(() => stop.TrySetResult());
        await server.StartAsync(port, onlyThisComputer, cancellationToken);
        terminal.Write(Texts.Get("Web_Started"));
        foreach (var address in server.Addresses)
        {
            terminal.Write("  " + address);
        }

        terminal.Write(Texts.Get("Web_HowToStop"));
        using var backups = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var saving = BackUpAsync(terminal, backups.Token);
        await stop.Task;
        await backups.CancelAsync();
        await saving;
        await server.StopAsync(CancellationToken.None);
        return Success;
    }

    /// <summary>Sans fenêtre ouverte, le serveur fait lui-même les sauvegardes réglées dans le logiciel.</summary>
    private async Task BackUpAsync(ITerminal terminal, CancellationToken cancellationToken)
    {
        var isStartup = true;
        using var timer = new PeriodicTimer(BackupCheckInterval);
        try
        {
            do
            {
                try
                {
                    await backup.RunIfDueAsync(isStartup, cancellationToken);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    terminal.WriteError(Texts.Format("Web_BackupFailed", exception.Message));
                }

                isStartup = false;
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
            // Le serveur s'arrête.
        }
    }

    private async Task<int> ListAsync(ITerminal terminal, CancellationToken cancellationToken)
    {
        var known = await accounts.ListAsync(cancellationToken);
        foreach (var account in known)
        {
            terminal.Write($"{account.Name}  ({account.Role.Label}{(account.IsDisabled ? ", " + Texts.Get("Web_Disabled") : null)})");
        }

        if (known.Count == 0)
        {
            terminal.Write(Texts.Get("Web_NoAccount"));
        }

        return Success;
    }

    private async Task<int> ListRolesAsync(ITerminal terminal, CancellationToken cancellationToken)
    {
        foreach (var role in await accounts.ListRolesAsync(cancellationToken))
        {
            terminal.Write($"{role.Label}  ({AccountLabels.Details(role)})");
        }

        return Success;
    }

    private async Task<int> AddAsync(string name, string roleName, ITerminal terminal, CancellationToken cancellationToken)
    {
        // « consultation-ia » s'écrit sans tiret dans le code.
        var key = roleName.Replace("-", string.Empty, StringComparison.Ordinal);
        var known = await accounts.ListRolesAsync(cancellationToken);
        var role = known.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
            ?? known.FirstOrDefault(entry => ReferenceEntry.Normalize(entry.Label) == ReferenceEntry.Normalize(roleName));
        if (role is null)
        {
            terminal.WriteError(AccountLabels.Describe(AccountProblem.RoleNotFound));
            await ListRolesAsync(terminal, cancellationToken);
            return WrongUsage;
        }

        return ReadNewPassword(terminal) is { } password
            ? Report(await accounts.AddAsync(name, role, password, isTemporary: false, cancellationToken), "Web_AccountAdded", name, terminal)
            : Failure;
    }

    private async Task<int> ChangePasswordAsync(string name, ITerminal terminal, CancellationToken cancellationToken)
    {
        if (await FindAsync(name, terminal, cancellationToken) is not { } account || ReadNewPassword(terminal) is not { } password)
        {
            return Failure;
        }

        return Report(await accounts.SetPasswordAsync(account.Id, password, isTemporary: false, cancellationToken), "Web_PasswordChanged", account.Name, terminal);
    }

    private async Task<int> DeleteAsync(string name, ITerminal terminal, CancellationToken cancellationToken) =>
        await FindAsync(name, terminal, cancellationToken) is { } account
            ? Report(await accounts.DeleteAsync(account.Id, cancellationToken), "Web_AccountDeleted", account.Name, terminal)
            : Failure;

    private async Task<Account?> FindAsync(string name, ITerminal terminal, CancellationToken cancellationToken)
    {
        var account = (await accounts.ListAsync(cancellationToken))
            .FirstOrDefault(known => string.Equals(known.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (account is null)
        {
            terminal.WriteError(AccountLabels.Describe(AccountProblem.NotFound));
        }

        return account;
    }

    private static string? ReadNewPassword(ITerminal terminal)
    {
        terminal.Write(Texts.Format("Web_PasswordRule", PasswordRules.MinLength));
        var password = terminal.ReadSecret(Texts.Get("Web_NewPassword"));
        if (password is not null && password == terminal.ReadSecret(Texts.Get("Web_NewPasswordAgain")))
        {
            return password;
        }

        terminal.WriteError(Texts.Get("Web_PasswordsDiffer"));
        return null;
    }

    private static int Report(AccountProblem? problem, string success, string name, ITerminal terminal)
    {
        if (problem is { } reason)
        {
            terminal.WriteError(AccountLabels.Describe(reason));
            return Failure;
        }

        terminal.Write(Texts.Format(success, name.Trim()));
        return Success;
    }
}
