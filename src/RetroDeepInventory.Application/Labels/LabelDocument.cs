using System.Globalization;
using System.Security;
using System.Text;
using Net.Codecrete.QrCodeGenerator;
using static RetroDeepInventory.Application.Exchange.OfficeFile;

namespace RetroDeepInventory.Application.Labels;

/// <summary>
/// Écrit des étiquettes dans un fichier Word ou LibreOffice, à retoucher puis à imprimer.
/// Un seul tableau, aux lignes de hauteur fixe, couvre toutes les pages. Chaque étiquette y prend deux cellules : le code QR et le texte.
/// </summary>
public static class LabelDocument
{
    /// <summary>Blanc entre le bord de l'étiquette et le contenu.</summary>
    private const double Padding = 2.5;

    /// <summary>Plus petit, le code devient difficile à lire. Plus grand, il prend la place du texte.</summary>
    private const double CodeShare = 0.45;
    private const int MaxText = 90;
    private const string OdtType = "application/vnd.oasis.opendocument.text";

    /// <param name="labels">Étiquettes, dans leur ordre.</param>
    /// <param name="sheet">Planche.</param>
    /// <param name="format">Type de fichier.</param>
    /// <param name="firstPosition">Première place libre d'une planche entamée, à partir de 1.</param>
    public static byte[] Write(IReadOnlyList<Label> labels, LabelSheet sheet, LabelFormat format, int firstPosition = 1)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentOutOfRangeException.ThrowIfLessThan(firstPosition, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstPosition, sheet.PerPage);
        List<Label?> places = [.. Enumerable.Repeat<Label?>(null, firstPosition - 1), .. labels];
        var rows = places.Chunk(sheet.Columns).Select(row => (IReadOnlyList<Label?>)[.. row, .. Enumerable.Repeat<Label?>(null, sheet.Columns - row.Length)]).ToList();
        return format == LabelFormat.Word ? WriteWord(rows, sheet) : WriteOpenDocument(rows, sheet);
    }

    private static double CodeSize(LabelSheet sheet) => Math.Min(sheet.Height - (2 * Padding), sheet.Width * CodeShare);

    private static double CodeCell(LabelSheet sheet) => CodeSize(sheet) + (2 * Padding);

    private static (int Name, int Detail) TextSizes(LabelSheet sheet, Label label) =>
        sheet.Width > 90 ? (label.Name.Length > 45 ? 11 : 14, 10) : (label.Name.Length > 30 ? 8 : 10, 8);

    private static byte[] Code(Label label) => QrCode.EncodeText(label.Address.AbsoluteUri, QrCode.Ecc.Medium).ToPngBitmap(border: 0, scale: 10);

    private static string Text(string text) =>
        SecurityElement.Escape(Readable(text.Length > MaxText ? text[..(char.IsHighSurrogate(text[MaxText - 1]) ? MaxText - 1 : MaxText)] + "…" : text));

    private static byte[] WriteWord(List<IReadOnlyList<Label?>> rows, LabelSheet sheet) => Package(archive =>
    {
        static int Twips(double millimetres) => (int)Math.Round(millimetres * 1440 / 25.4);
        static int Units(double millimetres) => (int)Math.Round(millimetres * 36_000);
        var (codeCell, textCell, gap) = (Twips(CodeCell(sheet)), Twips(sheet.Width) - Twips(CodeCell(sheet)), Twips(sheet.Gap));
        var codes = new List<byte[]>();
        var body = new StringBuilder();
        void AddCell(int width, string margin, string content) => body.Append(
            CultureInfo.InvariantCulture, $"<w:tc><w:tcPr><w:tcW w:w=\"{width}\" w:type=\"dxa\"/>{margin}<w:vAlign w:val=\"center\"/></w:tcPr>{content}</w:tc>");
        void EachColumn(Action<int, int> add)
        {
            for (var column = 0; column < sheet.Columns; column++)
            {
                add(column, column < sheet.Columns - 1 ? gap : 0);
            }
        }

        body.Append(CultureInfo.InvariantCulture, $"<w:tbl><w:tblPr><w:tblW w:w=\"{Twips(sheet.GridWidth)}\" w:type=\"dxa\"/><w:tblInd w:w=\"0\" w:type=\"dxa\"/><w:tblLayout w:type=\"fixed\"/><w:tblCellMar><w:left w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"0\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>");
        EachColumn((_, space) => body.Append(CultureInfo.InvariantCulture, $"<w:gridCol w:w=\"{codeCell}\"/><w:gridCol w:w=\"{textCell}\"/>{(space > 0 ? $"<w:gridCol w:w=\"{space}\"/>" : null)}"));
        body.Append("</w:tblGrid>");
        foreach (var row in rows)
        {
            body.Append(CultureInfo.InvariantCulture, $"<w:tr><w:trPr><w:cantSplit/><w:trHeight w:val=\"{Twips(sheet.Height)}\" w:hRule=\"exact\"/></w:trPr>");
            EachColumn((column, space) =>
            {
                var margin = $"<w:tcMar><w:right w:w=\"{Number(Twips(Padding / 2))}\" w:type=\"dxa\"/></w:tcMar>";
                if (row[column] is { } label)
                {
                    codes.Add(Code(label));
                    var (id, side, sizes) = (codes.Count, Units(CodeSize(sheet)), TextSizes(sheet, label));
                    AddCell(codeCell, string.Empty, string.Create(CultureInfo.InvariantCulture, $"<w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{side}\" cy=\"{side}\"/><wp:docPr id=\"{id}\" name=\"QR {id}\" descr=\"{Text(label.Address.AbsoluteUri)}\"/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"{id}\" name=\"QR {id}\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"r{id + 1}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{side}\" cy=\"{side}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>"));
                    var detail = string.IsNullOrWhiteSpace(label.Detail) ? null : string.Create(CultureInfo.InvariantCulture, $"<w:p><w:r><w:rPr><w:sz w:val=\"{sizes.Detail * 2}\"/></w:rPr><w:t>{Text(label.Detail)}</w:t></w:r></w:p>");
                    AddCell(textCell, margin, string.Create(CultureInfo.InvariantCulture, $"<w:p><w:r><w:rPr><w:b/><w:sz w:val=\"{sizes.Name * 2}\"/></w:rPr><w:t>{Text(label.Name)}</w:t></w:r></w:p>{detail}"));
                }
                else
                {
                    AddCell(codeCell, string.Empty, "<w:p/>");
                    AddCell(textCell, margin, "<w:p/>");
                }

                if (space > 0)
                {
                    AddCell(space, string.Empty, "<w:p/>");
                }
            });
            body.Append("</w:tr>");
        }

        // Word exige un paragraphe après un tableau : il est réduit au minimum pour ne pas créer de page vide.
        body.Append(CultureInfo.InvariantCulture, $"</w:tbl><w:p><w:pPr><w:spacing w:line=\"20\" w:lineRule=\"exact\"/><w:rPr><w:sz w:val=\"2\"/></w:rPr></w:pPr></w:p><w:sectPr><w:pgSz w:w=\"{Twips(LabelSheet.PageWidth)}\" w:h=\"{Twips(LabelSheet.PageHeight)}\"/><w:pgMar w:top=\"{Twips(sheet.TopMargin)}\" w:right=\"0\" w:bottom=\"0\" w:left=\"{Twips(sheet.SideMargin)}\" w:header=\"0\" w:footer=\"0\" w:gutter=\"0\"/></w:sectPr>");

        AddRawXml(archive, "[Content_Types].xml", """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="png" ContentType="image/png"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/><Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/></Types>""");
        AddXml(archive, "_rels/.rels", xml => WriteRelations(xml, ("officeDocument", "word/document.xml")));
        AddXml(archive, "word/_rels/document.xml.rels", xml => WriteRelations(
            xml, [("styles", "styles.xml"), .. codes.Select((_, index) => ("image", $"media/code{Number(index + 1)}.png"))]));
        AddRawXml(archive, "word/styles.xml", """<w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Arial" w:hAnsi="Arial" w:eastAsia="Arial" w:cs="Arial"/><w:sz w:val="16"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:before="0" w:after="0" w:line="240" w:lineRule="auto"/></w:pPr></w:pPrDefault></w:docDefaults></w:styles>""");
        AddRawXml(archive, "word/document.xml", $"""<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="{OfficeRelations}" xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"><w:body>{body}</w:body></w:document>""");
        for (var index = 0; index < codes.Count; index++)
        {
            AddPicture(archive, $"word/media/code{Number(index + 1)}.png", codes[index]);
        }
    });

    private static byte[] WriteOpenDocument(List<IReadOnlyList<Label?>> rows, LabelSheet sheet) => Package(archive =>
    {
        static string Size(double millimetres) => string.Create(CultureInfo.InvariantCulture, $"{millimetres:0.##}mm");
        const string Names = """xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" xmlns:style="urn:oasis:names:tc:opendocument:xmlns:style:1.0" xmlns:text="urn:oasis:names:tc:opendocument:xmlns:text:1.0" xmlns:table="urn:oasis:names:tc:opendocument:xmlns:table:1.0" xmlns:draw="urn:oasis:names:tc:opendocument:xmlns:drawing:1.0" xmlns:svg="urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0" xmlns:fo="urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0" xmlns:xlink="http://www.w3.org/1999/xlink" office:version="1.3" """;
        var codes = new List<byte[]>();
        var body = new StringBuilder();
        for (var column = 0; column < sheet.Columns; column++)
        {
            body.Append("<table:table-column table:style-name=\"code\"/><table:table-column table:style-name=\"texte\"/>");
            body.Append(column < sheet.Columns - 1 && sheet.Gap > 0 ? "<table:table-column table:style-name=\"espace\"/>" : null);
        }

        foreach (var row in rows)
        {
            body.Append("<table:table-row table:style-name=\"ligne\">");
            for (var column = 0; column < sheet.Columns; column++)
            {
                if (row[column] is { } label)
                {
                    codes.Add(Code(label));
                    var (id, side, sizes) = (codes.Count, Size(CodeSize(sheet)), TextSizes(sheet, label));
                    body.Append(CultureInfo.InvariantCulture, $"<table:table-cell table:style-name=\"cellule\"><text:p text:style-name=\"centre\"><draw:frame draw:name=\"QR {id}\" text:anchor-type=\"as-char\" svg:width=\"{side}\" svg:height=\"{side}\"><draw:image xlink:href=\"Pictures/code{id}.png\" xlink:type=\"simple\" xlink:show=\"embed\" xlink:actuate=\"onLoad\"/><svg:desc>{Text(label.Address.AbsoluteUri)}</svg:desc></draw:frame></text:p></table:table-cell>");
                    body.Append(CultureInfo.InvariantCulture, $"<table:table-cell table:style-name=\"cellule-texte\"><text:p text:style-name=\"nom{sizes.Name}\">{Text(label.Name)}</text:p>");
                    body.Append(string.IsNullOrWhiteSpace(label.Detail) ? null : string.Create(CultureInfo.InvariantCulture, $"<text:p text:style-name=\"detail{sizes.Detail}\">{Text(label.Detail)}</text:p>"));
                    body.Append("</table:table-cell>");
                }
                else
                {
                    body.Append("<table:table-cell table:style-name=\"cellule\"><text:p/></table:table-cell><table:table-cell table:style-name=\"cellule-texte\"><text:p/></table:table-cell>");
                }

                body.Append(column < sheet.Columns - 1 && sheet.Gap > 0 ? "<table:table-cell table:style-name=\"cellule\"><text:p/></table:table-cell>" : null);
            }

            body.Append("</table:table-row>");
        }

        static string Paragraph(string name, int size, string? bold = null) =>
            $"<style:style style:name=\"{name}{Number(size)}\" style:family=\"paragraph\"><style:text-properties style:font-name=\"Arial\" fo:font-size=\"{Number(size)}pt\"{bold}/></style:style>";
        static string Column(string name, double width) =>
            $"<style:style style:name=\"{name}\" style:family=\"table-column\"><style:table-column-properties style:column-width=\"{Size(width)}\"/></style:style>";
        const string Bold = " fo:font-weight=\"bold\"";
        const string Cell = "style:vertical-align=\"middle\" fo:border=\"none\" fo:padding=\"0mm\"";
        var styles = string.Concat(
            Column("code", CodeCell(sheet)), Column("texte", sheet.Width - CodeCell(sheet)), Column("espace", sheet.Gap),
            Paragraph("nom", 8, Bold), Paragraph("nom", 10, Bold), Paragraph("nom", 11, Bold), Paragraph("nom", 14, Bold), Paragraph("detail", 8), Paragraph("detail", 10));

        AddOpenDocumentType(archive, OdtType);
        AddRawXml(archive, "META-INF/manifest.xml", $"""<manifest:manifest xmlns:manifest="urn:oasis:names:tc:opendocument:xmlns:manifest:1.0" manifest:version="1.3"><manifest:file-entry manifest:full-path="/" manifest:media-type="{OdtType}"/><manifest:file-entry manifest:full-path="content.xml" manifest:media-type="text/xml"/><manifest:file-entry manifest:full-path="styles.xml" manifest:media-type="text/xml"/>{string.Concat(codes.Select((_, index) => $"<manifest:file-entry manifest:full-path=\"Pictures/code{Number(index + 1)}.png\" manifest:media-type=\"image/png\"/>"))}</manifest:manifest>""");
        AddRawXml(archive, "styles.xml", $"""<office:document-styles {Names}><office:automatic-styles><style:page-layout style:name="planche"><style:page-layout-properties fo:page-width="{Size(LabelSheet.PageWidth)}" fo:page-height="{Size(LabelSheet.PageHeight)}" fo:margin-top="{Size(sheet.TopMargin)}" fo:margin-bottom="0mm" fo:margin-left="{Size(sheet.SideMargin)}" fo:margin-right="0mm"/></style:page-layout></office:automatic-styles><office:master-styles><style:master-page style:name="Standard" style:page-layout-name="planche"/></office:master-styles></office:document-styles>""");
        AddRawXml(archive, "content.xml", $"""<office:document-content {Names}><office:font-face-decls><style:font-face style:name="Arial" svg:font-family="Arial" style:font-family-generic="swiss"/></office:font-face-decls><office:automatic-styles><style:style style:name="planche" style:family="table" style:master-page-name="Standard"><style:table-properties style:width="{Size(sheet.GridWidth)}" table:align="left" fo:margin="0mm" table:border-model="collapsing"/></style:style><style:style style:name="ligne" style:family="table-row"><style:table-row-properties style:row-height="{Size(sheet.Height)}" style:use-optimal-row-height="false" fo:keep-together="always"/></style:style><style:style style:name="cellule" style:family="table-cell"><style:table-cell-properties {Cell}/></style:style><style:style style:name="cellule-texte" style:family="table-cell"><style:table-cell-properties style:vertical-align="middle" fo:border="none" fo:padding="0mm" fo:padding-right="{Size(Padding / 2)}"/></style:style><style:style style:name="centre" style:family="paragraph"><style:paragraph-properties fo:text-align="center"/></style:style><style:style style:name="fin" style:family="paragraph"><style:paragraph-properties fo:line-height="1pt"/><style:text-properties fo:font-size="1pt"/></style:style>{styles}</office:automatic-styles><office:body><office:text><table:table table:name="planche" table:style-name="planche">{body}</table:table><text:p text:style-name="fin"/></office:text></office:body></office:document-content>""");
        for (var index = 0; index < codes.Count; index++)
        {
            AddPicture(archive, $"Pictures/code{Number(index + 1)}.png", codes[index]);
        }
    });
}
