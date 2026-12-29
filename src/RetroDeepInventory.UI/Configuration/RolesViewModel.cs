using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.UI.Configuration;

public sealed record RoleRow(AccountRole Role)
{
    public string Name => Role.Label;

    public string Details => AccountLabels.Details(Role);
}

/// <summary>Case d'un droit dans le rôle ouvert.</summary>
public sealed partial class RightRow(AccountRights right, Action<AccountRights, bool> change) : ObservableObject
{
    [ObservableProperty]
    private bool _isAllowed;

    public AccountRights Right => right;

    public string Label { get; } = AccountLabels.RightLabel(right);

    partial void OnIsAllowedChanged(bool value) => change(right, value);
}

/// <summary>Rôles des comptes web et leurs droits.</summary>
public sealed partial class RolesViewModel : ObservableObject
{
    private readonly IAccountService _accounts;
    private readonly Func<Func<Task>, Task> _guard;
    private readonly Func<Task> _reload;
    private bool _isFilling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFixed), nameof(CanEdit), nameof(CanDelete))]
    private RoleRow? _selected;

    /// <summary>Un nouveau rôle est en cours de saisie.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    private bool _isNew;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string? _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    private bool _isAskingToDelete;

    [ObservableProperty]
    private string? _message;

    /// <param name="accounts">Comptes et rôles.</param>
    /// <param name="guard">Montre une erreur au lieu de fermer l'application.</param>
    /// <param name="reload">Relit les comptes et les rôles.</param>
    public RolesViewModel(IAccountService accounts, Func<Func<Task>, Task> guard, Func<Task> reload)
    {
        (_accounts, _guard, _reload) = (accounts, guard, reload);
        Rights = [.. AccountRole.Choices.Select(right => new RightRow(right, Change))];
    }

    public ObservableCollection<RoleRow> Roles { get; } = [];

    public IReadOnlyList<RightRow> Rights { get; }

    public bool IsFixed => Selected is { Role.IsAdministration: true };

    public bool CanEdit => IsNew || Selected is { Role.IsAdministration: false };

    public bool CanDelete => !IsAskingToDelete && Selected is { Role.IsAdministration: false };

    private bool HasName => !string.IsNullOrWhiteSpace(Name);

    private AccountRights Chosen => Rights.Where(row => row.IsAllowed).Aggregate(AccountRights.None, (all, row) => all | row.Right);

    public void Show(IReadOnlyList<AccountRole> roles, Guid? selected)
    {
        ArgumentNullException.ThrowIfNull(roles);
        Roles.Clear();
        foreach (var role in roles)
        {
            Roles.Add(new RoleRow(role));
        }

        Selected = Roles.FirstOrDefault(row => row.Role.Id == selected);
    }

    partial void OnSelectedChanged(RoleRow? value)
    {
        IsAskingToDelete = false;
        if (value is not null)
        {
            IsNew = false;
            Message = null;
        }

        Fill(value?.Role.Label, value?.Role.Rights ?? AccountRights.None);
    }

    [RelayCommand]
    private void Create()
    {
        Selected = null;
        (IsNew, Message) = (true, null);
        Fill(null, AccountRights.None);
    }

    [RelayCommand(CanExecute = nameof(HasName))]
    private Task SaveAsync() => _guard(async () =>
    {
        var (id, name) = (Selected?.Role.Id, Name!.Trim());
        if (Report(await _accounts.SaveRoleAsync(id, name, Chosen)))
        {
            await _reload();
            Selected = Roles.FirstOrDefault(row => id is null ? row.Name == name : row.Role.Id == id);
            Message = Texts.Get("Role_Saved");
        }
    });

    [RelayCommand]
    private void AskToDelete() => IsAskingToDelete = true;

    [RelayCommand]
    private Task DeleteAsync() => _guard(async () =>
    {
        IsAskingToDelete = false;
        if (Selected is { } row && Report(await _accounts.DeleteRoleAsync(row.Role.Id)))
        {
            Selected = null;
            await _reload();
        }
    });

    private bool Report(AccountProblem? problem)
    {
        Message = problem is { } reason ? AccountLabels.Describe(reason) : null;
        return problem is null;
    }

    /// <summary>Cocher un droit coche ceux qu'il demande. Le décocher décoche ceux qui en dépendent.</summary>
    private void Change(AccountRights right, bool isAllowed)
    {
        if (!_isFilling)
        {
            Fill(Name, isAllowed ? AccountRole.Complete(Chosen) : AccountRole.Remove(Chosen, right));
        }
    }

    private void Fill(string? name, AccountRights rights)
    {
        _isFilling = true;
        Name = name;
        foreach (var row in Rights)
        {
            row.IsAllowed = rights.HasFlag(row.Right);
        }

        _isFilling = false;
    }
}
