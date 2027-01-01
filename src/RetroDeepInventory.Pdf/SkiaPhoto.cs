using RetroDeepInventory.Application.Web;
using SkiaSharp;

namespace RetroDeepInventory.Pdf;

internal sealed class SkiaPhoto : IPhotoResizer
{
    private const int Quality = 82;

    public ResizedPhoto? ToJpeg(string path, int maxSide)
    {
        using var image = Load(path, maxSide);
        return Encode(image);
    }

    public ResizedPhoto? ToJpeg(Stream content, int maxSide)
    {
        using var data = SKData.Create(content);
        using var image = Load(data, maxSide);
        return Encode(image);
    }

    private static ResizedPhoto? Encode(SKImage? image)
    {
        using var content = image?.Encode(SKEncodedImageFormat.Jpeg, Quality);
        return content is null ? null : new ResizedPhoto(content.ToArray(), image!.Width, image.Height);
    }

    /// <summary>Lit une photo dans le bon sens, réduite si elle est grande.</summary>
    public static SKImage? Load(string path, int maxSide)
    {
        using var data = SKData.Create(path);
        return Load(data, maxSide);
    }

    private static SKImage? Load(SKData? data, int maxSide)
    {
        using var codec = data is null ? null : SKCodec.Create(data);
        using var source = codec is null ? null : Decode(codec, maxSide);
        if (source is null)
        {
            return null;
        }

        var turned = codec!.EncodedOrigin >= SKEncodedOrigin.LeftTop;
        var (width, height) = turned ? (source.Height, source.Width) : (source.Width, source.Height);
        var scale = Math.Min(1f, (float)maxSide / Math.Max(width, height));
        using var surface = SKSurface.Create(new SKImageInfo(
            Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)), SKColorType.Rgba8888, SKAlphaType.Opaque));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale(scale);
        canvas.Concat(ToUpright(codec.EncodedOrigin, width, height));
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    /// <summary>Un JPEG se lit directement en plus petit : une photo de 48 millions de points prendrait sinon 200 Mo de mémoire.</summary>
    private static SKBitmap? Decode(SKCodec codec, int maxSide)
    {
        var full = codec.Info;
        var size = codec.GetScaledDimensions(Math.Min(1f, (float)maxSide / Math.Max(full.Width, full.Height)));

        // Le codec choisit la taille la plus proche, parfois trop petite pour rester nette.
        if (Math.Max(size.Width, size.Height) < Math.Min(maxSide, Math.Max(full.Width, full.Height)))
        {
            size = codec.GetScaledDimensions(Math.Min(1f, 2f * maxSide / Math.Max(full.Width, full.Height)));
        }

        var alpha = full.AlphaType == SKAlphaType.Unpremul ? SKAlphaType.Premul : full.AlphaType;
        return SKBitmap.Decode(codec, full.WithSize(size.Width, size.Height).WithAlphaType(alpha));
    }

    /// <summary>Un téléphone enregistre souvent la photo couchée, avec le sens à appliquer à côté.</summary>
    private static SKMatrix ToUpright(SKEncodedOrigin origin, float width, float height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
