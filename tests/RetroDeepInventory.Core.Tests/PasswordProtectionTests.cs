using System.Buffers.Binary;
using System.Text;
using RetroDeepInventory.Application.Exchange;

namespace RetroDeepInventory.Core.Tests;

public class PasswordProtectionTests
{
    private const string Password = "une phrase assez longue";
    private const int Block = 64 * 1024;
    private static readonly CancellationToken None = CancellationToken.None;

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(Block)]
    [InlineData((2 * Block) + 1)]
    public async Task Content_comes_back_unchanged(int size)
    {
        var content = Content(size);
        var secured = await EncryptAsync(content);

        Assert.True(await PasswordProtection.IsProtectedAsync(new MemoryStream(secured), None));
        Assert.Equal(content, await DecryptAsync(secured, Password));
    }

    [Fact]
    public async Task Content_is_unreadable_and_differs_each_time()
    {
        var content = Encoding.UTF8.GetBytes("Commodore 64 chez Camille");
        var first = await EncryptAsync(content);

        Assert.Equal(-1, first.AsSpan().IndexOf("Camille"u8));
        Assert.NotEqual(first, await EncryptAsync(content));
    }

    [Fact]
    public async Task A_wrong_password_or_a_changed_file_is_refused()
    {
        var secured = await EncryptAsync(Content(3 * Block));
        var sealedBlock = Block + 16;

        await RefusedAsync(secured, "un autre mot de passe");
        await RefusedAsync(secured[..^1], Password);
        await RefusedAsync(secured[..^sealedBlock], Password);
        await RefusedAsync([.. secured, 0], Password);

        var changed = secured.ToArray();
        changed[^20] ^= 1;
        await RefusedAsync(changed, Password);

        // Deux blocs échangés.
        var swapped = secured.ToArray();
        secured.AsSpan(28, sealedBlock).CopyTo(swapped.AsSpan(28 + sealedBlock));
        secured.AsSpan(28 + sealedBlock, sealedBlock).CopyTo(swapped.AsSpan(28));
        await RefusedAsync(swapped, Password);
    }

    [Fact]
    public async Task A_file_asking_for_endless_work_is_refused_at_once()
    {
        var secured = await EncryptAsync([1]);
        BinaryPrimitives.WriteInt32LittleEndian(secured.AsSpan(8), int.MaxValue);
        await RefusedAsync(secured, Password);
    }

    [Fact]
    public Task A_short_password_is_refused() => Assert.ThrowsAsync<ArgumentException>(() =>
        PasswordProtection.EncryptAsync(new MemoryStream(), new MemoryStream(), "court", None));

    private static byte[] Content(int size) => [.. Enumerable.Range(0, size).Select(index => (byte)(index % 251))];

    private static async Task RefusedAsync(byte[] content, string password) =>
        await Assert.ThrowsAsync<WrongPasswordException>(() => DecryptAsync(content, password));

    private static async Task<byte[]> EncryptAsync(byte[] content)
    {
        using var output = new MemoryStream();
        await PasswordProtection.EncryptAsync(new MemoryStream(content), output, Password, None);
        return output.ToArray();
    }

    private static async Task<byte[]> DecryptAsync(byte[] content, string password)
    {
        using var output = new MemoryStream();
        await PasswordProtection.DecryptAsync(new MemoryStream(content), output, password, None);
        return output.ToArray();
    }
}
