using System.Security.Cryptography;

namespace RetroDeepInventory.Application.Accounts;

public static class PasswordRules
{
    public const int MinLength = 12;
    public const int MaxLength = 200;

    // Sans les caractères qui se confondent : 0 et O, 1, l et I.
    private const string Letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Débuts et suites que les attaquants essaient en premier.</summary>
    private static readonly string[] Common =
    [
        "motdepasse", "password", "azerty", "qwerty", "qwertz", "123456", "abcdef", "administrat", "bienvenue", "welcome", "letmein",
        "iloveyou", "jetaime", "retrodeepinventory", "commodore64", "changeme",
    ];

    /// <summary>Un mot courant reste trop simple s'il occupe la moitié du mot de passe.</summary>
    public static AccountProblem? Check(string? password, string accountName)
    {
        ArgumentNullException.ThrowIfNull(accountName);
        if (password is null || password.Length < MinLength || password.Length > MaxLength)
        {
            return AccountProblem.PasswordLength;
        }

        var isWeak = password.Distinct().Count() < 5
            || Common.Append(accountName.Trim()).Any(word =>
                word.Length >= 3 && word.Length * 2 >= password.Length && password.Contains(word, StringComparison.OrdinalIgnoreCase));
        return isWeak ? AccountProblem.PasswordTooCommon : null;
    }

    /// <summary>Mot de passe provisoire, facile à recopier : quatre groupes de quatre caractères.</summary>
    public static string Generate() =>
        string.Join('-', Enumerable.Range(0, 4).Select(_ => RandomNumberGenerator.GetString(Letters, 4)));
}
