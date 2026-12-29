using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;

namespace RetroDeepInventory.Web;

/// <summary>Connexion d'un compte. Le compte est relu à chaque page : un rôle retiré ou un compte fermé agit tout de suite.</summary>
internal static class Session
{
    private const string StampClaim = "etat";
    private static readonly object AccountKey = new();

    public static Account? Current(HttpContext context) => context.Items[AccountKey] as Account;

    /// <summary>Nom de la règle réservée au rôle Administration. Les autres règles portent le nom de leur droit.</summary>
    public const string AdministrationOnly = nameof(AdministrationOnly);

    /// <summary>Le droit est lu dans le rôle au moment de la demande, jamais dans le navigateur.</summary>
    public static void AddPolicies(AuthorizationBuilder authorization)
    {
        void Add(string name, Func<Account, bool> allows) => authorization.AddPolicy(name, policy => policy.RequireAuthenticatedUser()
            .RequireAssertion(request => request.Resource is HttpContext context && Current(context) is { } account && allows(account)));

        Add(AdministrationOnly, account => account.IsAdministrator);
        foreach (var right in AccountRole.Choices)
        {
            Add(right.ToString(), account => account.Can(right));
        }
    }

    public static ClaimsPrincipal Create(Account account) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Name, account.Name),
            new Claim(StampClaim, account.Stamp.ToString()),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var accounts = context.HttpContext.RequestServices.GetRequiredService<IAccountService>();
        if (Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            && await accounts.FindAsync(id, context.HttpContext.RequestAborted) is { IsDisabled: false } account
            && context.Principal!.FindFirstValue(StampClaim) == account.Stamp.ToString())
        {
            context.HttpContext.Items[AccountKey] = account;
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync();
    }
}
