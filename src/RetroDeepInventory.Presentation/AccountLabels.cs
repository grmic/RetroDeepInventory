using RetroDeepInventory.Application.Accounts;

namespace RetroDeepInventory.Presentation;

/// <summary>Messages sur les comptes de l'accès web.</summary>
public static class AccountLabels
{
    public static string RightLabel(AccountRights right) => Texts.Get(right switch
    {
        AccountRights.Edit => "Right_Edit",
        AccountRights.Delete => "Right_Delete",
        AccountRights.Fill => "Right_Fill",
        AccountRights.PersonalData => "Right_PersonalData",
        AccountRights.Export => "Right_Export",
        AccountRights.SearchWithAi => "Right_SearchWithAi",
        AccountRights.TalkToAi => "Right_TalkToAi",
        _ => "Right_None",
    });

    /// <summary>Droits d'un rôle, sur une ligne.</summary>
    public static string Details(AccountRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return role.IsAdministration ? Texts.Get("Right_All")
            : role.Rights == AccountRights.None ? RightLabel(AccountRights.None)
            : string.Join(" · ", AccountRole.Choices.Where(right => role.Allows(right)).Select(RightLabel));
    }

    /// <summary>Rôle et réglages d'un compte, sur une ligne.</summary>
    public static string Details(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return string.Join(" · ", new[]
        {
            account.Role.Label,
            account.ShowsPersonalData && !account.Can(AccountRights.PersonalData) ? Texts.Get("Server_SeesPersonalData") : null,
            account.IsDisabled ? Texts.Get("Web_Disabled") : null,
        }.Where(text => text is not null));
    }

    public static string Describe(AccountImportProblem problem) => Texts.Get(problem switch
    {
        AccountImportProblem.WrongPassword => "Server_ImportWrongPassword",
        AccountImportProblem.NoAdministrator => "Server_ImportNoAdministrator",
        _ => "Server_ImportInvalid",
    });

    public static string Describe(AccountProblem problem) => problem switch
    {
        AccountProblem.InvalidName => Texts.Get("Web_InvalidName"),
        AccountProblem.DuplicateName => Texts.Get("Web_DuplicateName"),
        AccountProblem.PasswordLength => Texts.Format("Web_PasswordLength", PasswordRules.MinLength, PasswordRules.MaxLength),
        AccountProblem.PasswordTooCommon => Texts.Get("Web_PasswordTooCommon"),
        AccountProblem.SamePassword => Texts.Get("Web_SamePassword"),
        AccountProblem.RoleNotFound => Texts.Get("Role_NotFound"),
        AccountProblem.RoleInUse => Texts.Get("Role_InUse"),
        AccountProblem.FixedRole => Texts.Get("Role_Fixed"),
        AccountProblem.LastAdministrator => Texts.Get("Web_LastAdministrator"),
        _ => Texts.Get("Web_AccountNotFound"),
    };

    /// <summary>Raison reçue dans l'adresse de la page : un texte inconnu donne un message général.</summary>
    public static string DescribeChange(string? reason) => reason switch
    {
        "Different" => Texts.Get("Web_PasswordsDiffer"),
        _ => Enum.TryParse<AccountProblem>(reason, out var problem) && Enum.IsDefined(problem)
            ? Describe(problem)
            : Texts.Get("Web_WrongPassword"),
    };
}
