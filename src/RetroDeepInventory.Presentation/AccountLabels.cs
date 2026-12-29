using RetroDeepInventory.Application.Accounts;

namespace RetroDeepInventory.Presentation;

/// <summary>Messages sur les comptes de l'accès web.</summary>
public static class AccountLabels
{
    public static string RoleLabel(AccountRole role) =>
        Texts.Get(role == AccountRole.Administration ? "Web_RoleAdministration" : "Web_RoleConsultation");

    public static string Describe(AccountProblem problem) => problem switch
    {
        AccountProblem.InvalidName => Texts.Get("Web_InvalidName"),
        AccountProblem.DuplicateName => Texts.Get("Web_DuplicateName"),
        AccountProblem.PasswordLength => Texts.Format("Web_PasswordLength", PasswordRules.MinLength, PasswordRules.MaxLength),
        AccountProblem.PasswordTooCommon => Texts.Get("Web_PasswordTooCommon"),
        AccountProblem.SamePassword => Texts.Get("Web_SamePassword"),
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
