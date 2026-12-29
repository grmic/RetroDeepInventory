using ImageMagick;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Files;

/// <summary>Convertit une photo HEIC en JPEG. Le lieu et la date cachés dans l'original ne sont pas gardés.</summary>
internal static class HeicPhoto
{
    private const uint Quality = 92;

    /// <summary>Un iPhone fait des photos de 48 millions de points. Au-delà de ces limites, le fichier est refusé.</summary>
    private const ulong MaxPixels = 120_000_000;
    private const ulong MaxSide = 20_000;

    static HeicPhoto()
    {
        ResourceLimits.Width = MaxSide;
        ResourceLimits.Height = MaxSide;
        ResourceLimits.Area = MaxPixels;
        ResourceLimits.Memory = 1024UL * 1024 * 1024;

        // Pas de fichier temporaire : une image trop grande est refusée.
        ResourceLimits.Disk = 0;
        ResourceLimits.ListLength = 64;
    }

    public static async Task<Stream> ToJpegAsync(AttachmentSource source, CancellationToken cancellationToken)
    {
        using var original = new MemoryStream();
        await using (var input = await source.OpenAsync())
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (original.Length + read > AttachmentRules.MaxSizeFor(AttachmentKind.Photo))
                {
                    throw new AttachmentRejectedException(source.FileName, AttachmentProblem.TooLarge);
                }

                original.Write(buffer, 0, read);
            }
        }

        if (original.Length == 0)
        {
            throw new AttachmentRejectedException(source.FileName, AttachmentProblem.Empty);
        }

        if (!FileSignature.Matches(".heic", original.GetBuffer().AsSpan(0, (int)original.Length)))
        {
            throw new AttachmentRejectedException(source.FileName, AttachmentProblem.ContentMismatch);
        }

        original.Position = 0;
        return await Task.Run(() => Convert(original, source.FileName), cancellationToken);
    }

    private static MemoryStream Convert(Stream original, string fileName)
    {
        try
        {
            // Le format est imposé : la bibliothèque n'essaie aucun de ses autres lecteurs.
            using var photo = new MagickImage(original, new MagickReadSettings { Format = MagickFormat.Heic });
            photo.AutoOrient();

            // Un iPhone enregistre des couleurs plus étendues, que tous les écrans ne savent pas lire.
            photo.TransformColorSpace(ColorProfiles.SRGB);
            photo.BackgroundColor = MagickColors.White;
            photo.Alpha(AlphaAction.Remove);
            photo.Strip();
            photo.Quality = Quality;
            var converted = new MemoryStream();
            photo.Write(converted, MagickFormat.Jpeg);
            converted.Position = 0;
            return converted;
        }
        catch (MagickException)
        {
            throw new AttachmentRejectedException(fileName, AttachmentProblem.ContentMismatch);
        }
    }
}
