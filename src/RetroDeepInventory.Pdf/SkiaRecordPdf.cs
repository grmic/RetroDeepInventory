using System.Text;
using RetroDeepInventory.Application.Exchange.Tables;
using SkiaSharp;

namespace RetroDeepInventory.Pdf;

internal sealed class SkiaRecordPdf : IRecordPdf
{
    /// <summary>Au-delà, une photo est réduite : 1600 points suffisent pour une demi-page imprimée.</summary>
    private const int MaxPhotoSide = 1600;

    public byte[] Write(RecordDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var photos = document.Photos.Select(photo => (Image: Load(photo.Path), photo.Caption)).Where(photo => photo.Image is not null)
            .Select(photo => (photo.Image!, photo.Caption)).ToList();
        try
        {
            // Le nombre de pages n'est connu qu'après une première mise en page.
            var (_, count) = Draw(document, photos, null);
            return Draw(document, photos, count).Content;
        }
        finally
        {
            photos.ForEach(photo => photo.Item1.Dispose());
        }
    }

    private static (byte[] Content, int PageCount) Draw(
        RecordDocument document, List<(SKImage Image, string? Caption)> photos, int? pageCount)
    {
        using var output = new MemoryStream();
        int count;
        using (var pdf = SKDocument.CreatePdf(output, new SKDocumentPdfMetadata
        {
            Title = document.Title,
            Creator = "RetroDeepInventory",
            EncodingQuality = 85,
            RasterDpi = 150,
        }))
        {
            using var page = new PageWriter(pdf, document.Title, pageCount);
            page.WriteTitle(document.Title);
            page.WriteFields(document.Fields);
            foreach (var list in document.Lists)
            {
                page.WriteHeading(list.Title);
                foreach (var row in list.Rows)
                {
                    page.WriteFields(row);
                    page.WriteSeparator();
                }
            }

            if (photos.Count > 0)
            {
                page.WriteHeading(document.PhotosTitle);
                page.WritePhotos(photos);
            }

            count = page.Finish();
            pdf.Close();
        }

        return (output.ToArray(), count);
    }

    /// <summary>Lit une photo dans le bon sens, réduite si elle est grande.</summary>
    private static SKImage? Load(string path)
    {
        using var data = SKData.Create(path);
        using var codec = data is null ? null : SKCodec.Create(data);
        using var source = codec is null ? null : SKBitmap.Decode(codec);
        if (source is null)
        {
            return null;
        }

        var turned = codec!.EncodedOrigin >= SKEncodedOrigin.LeftTop;
        var (width, height) = turned ? (source.Height, source.Width) : (source.Width, source.Height);
        var scale = Math.Min(1f, (float)MaxPhotoSide / Math.Max(width, height));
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

    /// <summary>Écrit de haut en bas et change de page quand il n'y a plus de place.</summary>
    private sealed class PageWriter : IDisposable
    {
        private const float Width = 595;
        private const float Height = 842;
        private const float Margin = 44;
        private const float Bottom = Height - 56;
        private const float LabelWidth = 150;
        private const float LineHeight = 14;
        private const float PhotoGap = 14;
        private const float MaxPhotoHeight = 260;

        private static readonly SKColor Accent = new(0x1F, 0x4E, 0x79);

        private readonly SKDocument _pdf;
        private readonly string _title;
        private readonly int? _pageCount;
        private readonly TextStyle _titleStyle = new(20, true, Accent);
        private readonly TextStyle _headingStyle = new(13, true, Accent);
        private readonly TextStyle _labelStyle = new(9.5f, false, new SKColor(0x60, 0x60, 0x60));
        private readonly TextStyle _textStyle = new(10, false, SKColors.Black);
        private readonly TextStyle _smallStyle = new(8, false, new SKColor(0x60, 0x60, 0x60));
        private readonly SKPaint _line = new() { Color = new SKColor(0xCC, 0xCC, 0xCC), StrokeWidth = 0.6f };
        private SKCanvas _canvas;
        private int _page;
        private float _y;

        public PageWriter(SKDocument pdf, string title, int? pageCount)
        {
            (_pdf, _title, _pageCount) = (pdf, title, pageCount);
            _canvas = StartPage();
        }

        public void Dispose()
        {
            foreach (var style in new[] { _titleStyle, _headingStyle, _labelStyle, _textStyle, _smallStyle })
            {
                style.Dispose();
            }

            _line.Dispose();
        }

        public int Finish()
        {
            EndPage();
            return _page;
        }

        public void WriteTitle(string text)
        {
            foreach (var line in _titleStyle.Wrap(text, Width - (2 * Margin)))
            {
                _titleStyle.Draw(_canvas, line, Margin, _y + 18);
                _y += 26;
            }

            _y += 6;
        }

        public void WriteHeading(string text)
        {
            _y += 12;
            // Un titre ne reste pas seul en bas d'une page.
            Reserve(60);
            _headingStyle.Draw(_canvas, text, Margin, _y + 12);
            _y += 18;
            _canvas.DrawLine(Margin, _y, Width - Margin, _y, _line);
            _y += 6;
        }

        public void WriteFields(IReadOnlyList<RecordField> fields)
        {
            foreach (var field in fields)
            {
                var labels = _labelStyle.Wrap(field.Label, LabelWidth - 10);
                var values = _textStyle.Wrap(field.Value, Width - (2 * Margin) - LabelWidth);
                for (var index = 0; index < Math.Max(labels.Count, values.Count); index++)
                {
                    Reserve(LineHeight);
                    if (index < labels.Count)
                    {
                        _labelStyle.Draw(_canvas, labels[index], Margin, _y + 10);
                    }

                    if (index < values.Count)
                    {
                        _textStyle.Draw(_canvas, values[index], Margin + LabelWidth, _y + 10);
                    }

                    _y += LineHeight;
                }

                _y += 2;
            }
        }

        public void WriteSeparator()
        {
            _y += 2;
            _canvas.DrawLine(Margin, _y, Width - Margin, _y, _line);
            _y += 6;
        }

        /// <summary>Deux photos par rangée.</summary>
        public void WritePhotos(IReadOnlyList<(SKImage Image, string? Caption)> photos)
        {
            const float column = (Width - (2 * Margin) - PhotoGap) / 2;
            foreach (var row in photos.Chunk(2))
            {
                var cells = row.Select(photo =>
                {
                    var scale = Math.Min(column / photo.Image.Width, MaxPhotoHeight / photo.Image.Height);
                    return (photo.Image, Size: new SKSize(photo.Image.Width * scale, photo.Image.Height * scale),
                        Caption: _smallStyle.Wrap(photo.Caption ?? string.Empty, column));
                }).ToList();
                var pictureHeight = cells.Max(cell => cell.Size.Height);
                var height = pictureHeight + 6 + (cells.Max(cell => cell.Caption.Count) * 11);
                Reserve(height);
                var x = Margin;
                foreach (var (image, size, caption) in cells)
                {
                    _canvas.DrawImage(
                        image, SKRect.Create(x, _y, size.Width, size.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                    for (var line = 0; line < caption.Count; line++)
                    {
                        _smallStyle.Draw(_canvas, caption[line], x, _y + pictureHeight + 11 + (line * 11));
                    }

                    x += column + PhotoGap;
                }

                _y += height + PhotoGap;
            }
        }

        private void Reserve(float height)
        {
            if (_y + height > Bottom)
            {
                EndPage();
                _canvas = StartPage();
            }
        }

        private SKCanvas StartPage()
        {
            _page++;
            _y = Margin;
            return _pdf.BeginPage(Width, Height);
        }

        private void EndPage()
        {
            var number = $"{_page} / {_pageCount ?? _page}";
            _smallStyle.Draw(_canvas, number, Width - Margin - _smallStyle.Measure(number), Height - 30);
            _smallStyle.Draw(_canvas, _smallStyle.Wrap(_title, Width - (2 * Margin) - 80)[0], Margin, Height - 30);
            _pdf.EndPage();
        }
    }

    /// <summary>Taille et couleur d'un texte. Un caractère absent de la police, comme un nom japonais, en utilise une autre.</summary>
    private sealed class TextStyle : IDisposable
    {
        private readonly Dictionary<Rune, SKFont> _fontOf = [];
        private readonly Dictionary<string, SKFont> _others = [];
        private readonly SKFontStyle _style;
        private readonly SKFont _font;
        private readonly SKPaint _paint;

        public TextStyle(float size, bool isBold, SKColor color)
        {
            _style = isBold ? SKFontStyle.Bold : SKFontStyle.Normal;
            _font = Create(SKTypeface.FromFamilyName(null, _style), size);
            _paint = new SKPaint { Color = color, IsAntialias = true };
        }

        public void Dispose()
        {
            _font.Dispose();
            _paint.Dispose();
            foreach (var font in _others.Values)
            {
                font.Dispose();
            }
        }

        public float Measure(string text) => Runs(text).Sum(run => run.Font.MeasureText(run.Text));

        public void Draw(SKCanvas canvas, string text, float x, float y)
        {
            foreach (var (font, run) in Runs(text))
            {
                if (font == _font)
                {
                    canvas.DrawText(run, x, y, SKTextAlign.Left, font, _paint);
                }
                else
                {
                    // Dessiné sans la police : une police japonaise entière ajouterait plusieurs mégaoctets au fichier.
                    using var outline = font.GetTextPath(run, new SKPoint(x, y));
                    canvas.DrawPath(outline, _paint);
                }

                x += font.MeasureText(run);
            }
        }

        /// <summary>Coupe entre les mots, ou dans un mot plus long que la ligne.</summary>
        public List<string> Wrap(string text, float width)
        {
            var lines = new List<string>();
            foreach (var paragraph in text.ReplaceLineEndings("\n").Replace('\t', ' ').Split('\n'))
            {
                var line = string.Empty;
                foreach (var word in paragraph.Split(' '))
                {
                    var longer = line.Length == 0 ? word : $"{line} {word}";
                    if (Measure(longer) <= width)
                    {
                        line = longer;
                        continue;
                    }

                    if (line.Length > 0)
                    {
                        lines.Add(line);
                    }

                    line = string.Empty;
                    foreach (var rune in word.EnumerateRunes())
                    {
                        if (line.Length > 0 && Measure(line + rune) > width)
                        {
                            lines.Add(line);
                            line = string.Empty;
                        }

                        line += rune;
                    }
                }

                lines.Add(line);
            }

            return lines;
        }

        private IEnumerable<(SKFont Font, string Text)> Runs(string text)
        {
            var run = new StringBuilder();
            var current = _font;
            foreach (var rune in text.EnumerateRunes().Where(rune => !Rune.IsControl(rune)))
            {
                var font = FontFor(rune);
                if (font != current && run.Length > 0)
                {
                    yield return (current, run.ToString());
                    run.Clear();
                }

                current = font;
                run.Append(rune);
            }

            if (run.Length > 0)
            {
                yield return (current, run.ToString());
            }
        }

        private SKFont FontFor(Rune rune)
        {
            if (_fontOf.TryGetValue(rune, out var known))
            {
                return known;
            }

            var font = _font;
            if (!_font.ContainsGlyph(rune.Value)
                && SKFontManager.Default.MatchCharacter(null, _style, null, rune.Value) is { } typeface
                && !_others.TryGetValue(typeface.FamilyName, out font!))
            {
                font = _others[typeface.FamilyName] = Create(typeface, _font.Size);
            }

            return _fontOf[rune] = font;
        }

        private static SKFont Create(SKTypeface typeface, float size) => new(typeface, size) { Subpixel = true, LinearMetrics = true };
    }
}
