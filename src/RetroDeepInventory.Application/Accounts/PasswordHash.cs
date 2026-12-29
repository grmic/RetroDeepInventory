using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;

namespace RetroDeepInventory.Application.Accounts;

/// <summary>
/// Empreinte d'un mot de passe : PBKDF2-SHA512 avec un sel aléatoire. Le mot de passe ne peut pas être retrouvé.
/// Format : « pbkdf2-sha512$itérations$sel$empreinte ». La méthode voyage avec l'empreinte, pour pouvoir être renforcée.
/// </summary>
public static class PasswordHash
{
    /// <summary>L'OWASP recommande au moins 220 000 (décembre 2026).</summary>
    private const int Iterations = 300_000;
    private const int MaxIterations = 5_000_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const string Method = "pbkdf2-sha512";

    /// <summary>Compte inexistant : la réponse prend le même temps et ne révèle pas quels noms existent.</summary>
    private static readonly Lazy<string> Decoy = new(() => Create(Guid.NewGuid().ToString()));

    public static string Create(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Method}${Iterations}${Base64Url.EncodeToString(salt)}${Base64Url.EncodeToString(Compute(password, salt, Iterations))}");
    }

    public static bool Verify(string? hash, string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (Parse(hash ?? Decoy.Value) is not var (iterations, salt, expected))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Compute(password, salt, iterations), expected) && hash is not null;
    }

    public static bool IsValid(string? hash) => hash is not null && Parse(hash) is not null;

    /// <summary>Une empreinte plus faible est recalculée à la prochaine connexion réussie.</summary>
    public static bool IsOutdated(string hash) => Parse(hash) is not { Iterations: >= Iterations };

    private static byte[] Compute(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password.Normalize(), salt, iterations, HashAlgorithmName.SHA512, HashSize);

    private static (int Iterations, byte[] Salt, byte[] Hash)? Parse(string text)
    {
        if (text.Split('$') is not [Method, var count, var salt, var hash]
            || !int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations is < 1 or > MaxIterations
            || !Base64Url.IsValid(salt) || !Base64Url.IsValid(hash))
        {
            return null;
        }

        var (saltBytes, hashBytes) = (Base64Url.DecodeFromChars(salt), Base64Url.DecodeFromChars(hash));
        return saltBytes.Length >= SaltSize && hashBytes.Length == HashSize ? (iterations, saltBytes, hashBytes) : null;
    }
}
