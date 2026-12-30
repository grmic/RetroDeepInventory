using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Files;

namespace RetroDeepInventory.Files.Tests;

public sealed class LocalAttachmentStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("retrodeep-").FullName;
    private readonly IAttachmentStore _store;

    public LocalAttachmentStoreTests() => _store = new ServiceCollection()
        .AddFilesModule(_root)
        .BuildServiceProvider()
        .GetRequiredService<IAttachmentStore>();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Stores_and_deletes_a_document_under_a_generated_name()
    {
        var stored = await _store.StoreAsync(Source("../../Manuel C64.PDF", "%PDF-1.4"u8.ToArray()), AttachmentKind.Document, CancellationToken.None);

        Assert.Matches("^[0-9a-f]{32}\\.pdf$", stored.StoredName);
        Assert.Equal(8, stored.Size);
        var path = _store.FindPath(stored.StoredName);
        Assert.Equal(Path.Combine(_root, "fichiers"), Path.GetDirectoryName(path));

        _store.Delete(stored.StoredName);
        Assert.Null(_store.FindPath(stored.StoredName));
    }

    [Fact]
    public async Task Stores_an_epub_book()
    {
        using var content = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(content, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            await using var entry = archive.CreateEntry("mimetype", System.IO.Compression.CompressionLevel.NoCompression).Open();
            await entry.WriteAsync("application/epub+zip"u8.ToArray(), CancellationToken.None);
        }

        var stored = await _store.StoreAsync(Source("Livre.epub", content.ToArray()), AttachmentKind.Document, CancellationToken.None);
        Assert.Matches("^[0-9a-f]{32}\\.epub$", stored.StoredName);
    }

    [Theory]
    [InlineData("jeu.exe", "MZ", AttachmentKind.Document, AttachmentProblem.UnsupportedType)]
    [InlineData("script", "#!/bin/sh", AttachmentKind.Document, AttachmentProblem.UnsupportedType)]
    [InlineData("manuel.pdf", "%PDF-", AttachmentKind.Photo, AttachmentProblem.UnsupportedType)]
    [InlineData("photo.jpg", "<html>", AttachmentKind.Photo, AttachmentProblem.ContentMismatch)]
    [InlineData("notes.txt", "a\0b", AttachmentKind.Document, AttachmentProblem.ContentMismatch)]
    [InlineData("livre.epub", "PK archive quelconque, sans la marque attendue d'un livre", AttachmentKind.Document, AttachmentProblem.ContentMismatch)]
    [InlineData("vide.txt", "", AttachmentKind.Document, AttachmentProblem.Empty)]
    [InlineData("vide.heic", "", AttachmentKind.Photo, AttachmentProblem.Empty)]
    [InlineData("page.heic", "<svg xmlns='http://www.w3.org/2000/svg'/>", AttachmentKind.Photo, AttachmentProblem.ContentMismatch)]
    [InlineData("faux.HEIC", "    ftypheicrien d'autre", AttachmentKind.Photo, AttachmentProblem.ContentMismatch)]
    public async Task Refuses_unsafe_files(string name, string content, AttachmentKind kind, AttachmentProblem expected)
    {
        var refused = await Assert.ThrowsAsync<AttachmentRejectedException>(() =>
            _store.StoreAsync(Source(name, System.Text.Encoding.ASCII.GetBytes(content)), kind, CancellationToken.None));

        Assert.Equal(expected, refused.Problem);
        Assert.True(!Directory.Exists(Path.Combine(_root, "fichiers")) || Directory.GetFiles(Path.Combine(_root, "fichiers")).Length == 0);
    }

    [Fact]
    public async Task An_iphone_photo_becomes_an_upright_jpeg_without_its_place()
    {
        using var sample = new MemoryStream();
        await typeof(LocalAttachmentStoreTests).Assembly.GetManifestResourceStream("iphone.heic")!.CopyToAsync(sample, CancellationToken.None);
        Assert.Contains("SECRET", System.Text.Encoding.Latin1.GetString(sample.ToArray()), StringComparison.Ordinal);

        foreach (var kind in new[] { AttachmentKind.Photo, AttachmentKind.Document })
        {
            var stored = await _store.StoreAsync(Source("IMG_0042.HEIC", sample.ToArray()), kind, CancellationToken.None);
            Assert.Matches("^[0-9a-f]{32}\\.jpg$", stored.StoredName);
            Assert.Equal("IMG_0042.jpg", stored.FileName);
            var content = await File.ReadAllBytesAsync(_store.FindPath(stored.StoredName)!, CancellationToken.None);
            Assert.Equal(stored.Size, content.Length);
            Assert.DoesNotContain("SECRET", System.Text.Encoding.Latin1.GetString(content), StringComparison.Ordinal);

            // La photo est couchée dans le fichier : rouge à gauche, donc en haut une fois redressée.
            using var photo = new ImageMagick.MagickImage(content);
            Assert.Equal((200u, 320u), (photo.Width, photo.Height));
            var pixels = photo.GetPixels();
            Assert.True(pixels.GetPixel(100, 20).ToColor() is { R: > 150, B: < 90 });
            Assert.True(pixels.GetPixel(100, 300).ToColor() is { R: < 90, B: > 150 });
        }

        // Une base importée ne peut pas contenir un HEIC gardé tel quel.
        var restored = await _store.TryRestoreAsync(
            $"{Guid.NewGuid():N}.heic", AttachmentKind.Photo, () => new MemoryStream(sample.ToArray()), CancellationToken.None);
        Assert.False(restored);
    }

    [Fact]
    public async Task Stops_a_file_that_is_too_large()
    {
        var content = new byte[AttachmentRules.MaxSizeFor(AttachmentKind.Photo) + 1];
        content[0] = 0xFF;
        content[1] = 0xD8;
        content[2] = 0xFF;

        var refused = await Assert.ThrowsAsync<AttachmentRejectedException>(() =>
            _store.StoreAsync(Source("photo.jpeg", content), AttachmentKind.Photo, CancellationToken.None));
        Assert.Equal(AttachmentProblem.TooLarge, refused.Problem);
    }

    [Theory]
    [InlineData("../collection.db")]
    [InlineData("..")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("")]
    public void Never_leaves_its_folder(string storedName)
    {
        Assert.Throws<ArgumentException>(() => _store.FindPath(storedName));
        Assert.Throws<ArgumentException>(() => _store.Delete(storedName));
    }

    private static AttachmentSource Source(string name, byte[] content) =>
        new(name, () => Task.FromResult<Stream>(new MemoryStream(content)));
}
