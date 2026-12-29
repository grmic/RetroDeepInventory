using RetroDeepInventory.Application.Accounts;

namespace RetroDeepInventory.Presentation;

/// <summary>Messages sur les comptes de l'accès web.</summary>
public static class AccountLabels
{
    /// <summary>Rôles à proposer, du plus limité au plus étendu.</summary>
    public static IReadOnlyList<AccountRole> Roles { get; } = [AccountRole.Consultation, AccountRole.ConsultationIa, AccountRole.Administration];

    public static string RoleLabel(AccountRole role) => Texts.Get(role switch
    {
        AccountRole.Administration => "Web_RoleAdministration",
        AccountRole.ConsultationIa => "Web_RoleAiReader",
        _ => "Web_RoleConsultation",
    });

    /// <summary>Rôle et réglages d'un compte, sur une ligne.</summary>
    public static string Details(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return string.Join(" · ", new[]
        {
            RoleLabel(account.Role),
            account is { IsAdministrator: false, ShowsPersonalData: true } ? Texts.Get("Server_SeesPersonalData") : null,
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
