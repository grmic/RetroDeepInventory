using System.IO.Compression;
using System.Xml.Linq;
using RetroDeepInventory.Application.Labels;

namespace RetroDeepInventory.Core.Tests;

public class LabelTests
{
    private static readonly Uri Address = new("https://mac-de-zem.local:8443/fiche/01a2c07b-e825-75ec-9513-57df6eea90e3");

    [Fact]
    public void Every_sheet_fits_on_its_page() => Assert.All(LabelSheet.All, sheet =>
    {
        Assert.InRange(sheet.SideMargin, 0, 10);
        Assert.InRange(sheet.TopMargin, 0.4, 20);
    });

    [Theory]
    [InlineData(LabelFormat.Word, "word/document.xml", "word/media/", "tr")]
    [InlineData(LabelFormat.OpenDocument, "content.xml", "Pictures/", "table-row")]
    public void A_label_has_its_code_and_its_text(LabelFormat format, string content, string pictures, string row)
    {
        var folder = Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS");
        foreach (var sheet in LabelSheet.All)
        {
            List<Label> labels =
            [
                new("Commodore <64> & \u0001C", "Commodore · 1982", Address),
                new("Shadow of the Beast, version « collector » avec un nom vraiment très long pour une étiquette, trop long même", null, Address),
                .. Enumerable.Range(1, sheet.PerPage).Select(number => new Label($"Amiga {number}", "Commodore · 1987", Address)),
            ];

            // Deux places déjà utilisées : la dernière étiquette passe sur une deuxième page.
            var file = LabelDocument.Write(labels, sheet, format, firstPosition: 3);
            if (folder is not null)
            {
                File.WriteAllBytes(Path.Combine(folder, $"etiquettes-{sheet.Key}.{(format == LabelFormat.Word ? "docx" : "odt")}"), file);
            }

            using var archive = new ZipArchive(new MemoryStream(file));
            Assert.All(archive.Entries.Where(entry => entry.Name.EndsWith(".xml", StringComparison.Ordinal)), entry => Read(entry));
            Assert.Equal(labels.Count, archive.Entries.Count(entry => entry.FullName.StartsWith(pictures, StringComparison.Ordinal)));
            var document = Read(archive.GetEntry(content)!);
            Assert.Equal(sheet.Rows + (int)Math.Ceiling(4d / sheet.Columns), document.Descendants().Count(element => element.Name.LocalName == row));
            Assert.Contains("Commodore <64> & C", document.Root!.Value, StringComparison.Ordinal);
            Assert.DoesNotContain("trop long même", document.Root.Value, StringComparison.Ordinal);
        }
    }

    private static XDocument Read(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }
}
