using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

    public static ClaimsPrincipal Create(Account account) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Name, account.Name),
            new Claim(ClaimTypes.Role, account.Role.ToString()),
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
