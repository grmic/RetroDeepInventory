using System.Buffers.Binary;
using System.Security.Cryptography;

namespace RetroDeepInventory.Application.Exchange;

/// <summary>Mot de passe faux ou fichier modifié. Les deux cas ne peuvent pas être distingués.</summary>
public sealed class WrongPasswordException() : Exception("Mot de passe faux ou fichier modifié.");

/// <summary>
/// Chiffre un export en AES-256-GCM, avec une clé tirée du mot de passe par PBKDF2-SHA512.
/// Format : marque (8 octets), nombre d'itérations (4), sel (16), puis des blocs de 64 Kio suivis chacun de leur sceau (16).
/// Le numéro du bloc forme le nonce, et le dernier bloc est signalé : un bloc déplacé, retiré ou coupé est refusé.
/// </summary>
public static class PasswordProtection
{
    public const int MinPasswordLength = 12;

    private const int Iterations = 600_000;
    private const int MaxIterations = 5_000_000;
    private const int SaltSize = 16;
    private const int TagSize = 16;
    private const int BlockSize = 64 * 1024;
    private const int HeaderSize = 8 + sizeof(int) + SaltSize;

    private static ReadOnlySpan<byte> Mark => "RDIPWD1\n"u8;

    public static async Task EncryptAsync(
        Stream source, Stream destination, string password, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length < MinPasswordLength)
        {
            throw new ArgumentException("Mot de passe trop court.", nameof(password));
        }

        var header = new byte[HeaderSize];
        Mark.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(Mark.Length), Iterations);
        RandomNumberGenerator.Fill(header.AsSpan(HeaderSize - SaltSize));
        await destination.WriteAsync(header, cancellationToken);

        using var cipher = await CreateCipherAsync(password, header, Iterations, cancellationToken);
        var plain = new byte[BlockSize];
        var next = new byte[BlockSize];
        var sealedBlock = new byte[BlockSize + TagSize];
        var size = await FillAsync(source, plain, cancellationToken);
        for (long number = 0; ; number++)
        {
            var nextSize = size < BlockSize ? 0 : await FillAsync(source, next, cancellationToken);
            var isLast = nextSize == 0;
            cipher.Encrypt(
                Nonce(number, isLast), plain.AsSpan(0, size), sealedBlock.AsSpan(0, size), sealedBlock.AsSpan(size, TagSize), header);
            await destination.WriteAsync(sealedBlock.AsMemory(0, size + TagSize), cancellationToken);
            if (isLast)
            {
                return;
            }

            (plain, next) = (next, plain);
            size = nextSize;
        }
    }

    /// <summary>Lit la marque au début du flux, puis revient au début.</summary>
    public static async Task<bool> IsProtectedAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var start = new byte[Mark.Length];
        var read = await FillAsync(source, start, cancellationToken);
        source.Position = 0;
        return read == start.Length && Mark.SequenceEqual(start);
    }

    /// <exception cref="WrongPasswordException">Le contenu ne peut pas être vérifié.</exception>
    public static async Task DecryptAsync(
        Stream source, Stream destination, string password, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(password);
        var header = new byte[HeaderSize];
        var iterations = await FillAsync(source, header, cancellationToken) == HeaderSize && header.AsSpan().StartsWith(Mark)
            ? BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(Mark.Length))
            : 0;

        // Un fichier piégé pourrait demander des heures de calcul.
        if (iterations is < 1 or > MaxIterations)
        {
            throw new WrongPasswordException();
        }

        using var cipher = await CreateCipherAsync(password, header, iterations, cancellationToken);
        var block = new byte[BlockSize + TagSize];
        var next = new byte[BlockSize + TagSize];
        var plain = new byte[BlockSize];
        var size = await FillAsync(source, block, cancellationToken);
        for (long number = 0; ; number++)
        {
            var nextSize = size < block.Length ? 0 : await FillAsync(source, next, cancellationToken);
            var isLast = nextSize == 0;
            var length = size - TagSize;
            if (length < 0)
            {
                throw new WrongPasswordException();
            }

            try
            {
                cipher.Decrypt(
                    Nonce(number, isLast), block.AsSpan(0, length), block.AsSpan(length, TagSize), plain.AsSpan(0, length), header);
            }
            catch (AuthenticationTagMismatchException)
            {
                throw new WrongPasswordException();
            }

            await destination.WriteAsync(plain.AsMemory(0, length), cancellationToken);
            if (isLast)
            {
                return;
            }

            (block, next) = (next, block);
            size = nextSize;
        }
    }

    private static async Task<AesGcm> CreateCipherAsync(
        string password, byte[] header, int iterations, CancellationToken cancellationToken)
    {
        // Le calcul est lent exprès : il ne doit pas figer l'écran.
        var key = await Task.Run(
            () => Rfc2898DeriveBytes.Pbkdf2(
                password.Normalize(), header.AsSpan(HeaderSize - SaltSize), iterations, HashAlgorithmName.SHA512, 32),
            cancellationToken);
        try
        {
            return new AesGcm(key, TagSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    // La clé change à chaque export grâce au sel : le numéro du bloc suffit donc à ne jamais répéter un nonce.
    private static byte[] Nonce(long number, bool isLast)
    {
        var nonce = new byte[12];
        BinaryPrimitives.WriteInt64LittleEndian(nonce, number);
        nonce[^1] = isLast ? (byte)1 : (byte)0;
        return nonce;
    }

    private static Task<int> FillAsync(Stream source, byte[] buffer, CancellationToken cancellationToken) =>
        source.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).AsTask();
}
