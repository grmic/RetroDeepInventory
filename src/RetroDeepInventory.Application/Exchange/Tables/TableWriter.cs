using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml;
using RetroDeepInventory.Application.Web;

namespace RetroDeepInventory.Application.Exchange.Tables;

/// <summary>Tableau prêt à écrire. Une cellule contient un texte, un nombre, une date, une photo ou rien. Les photos sont dans la première colonne.</summary>
internal sealed record Table(string Title, string Language, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

/// <summary>Écrit un tableau dans chaque format. Dans Excel et LibreOffice, un texte reste un texte, jamais une formule.</summary>
internal static class TableWriter
{
    /// <summary>Limite d'une cellule Excel.</summary>
    private const int MaxCellText = 32_767;

    private const string HtmlStyle =
        "body{font-family:system-ui,sans-serif;margin:1.5rem}table{border-collapse:collapse}"
        + "th,td{border:1px solid #bbb;padding:.35rem .6rem;text-align:left;vertical-align:top}th{background:#eee}"
        + "thead th{position:sticky;top:0}.n{text-align:right}figure{margin:1rem 0}img{max-width:100%;max-height:40rem}td img{display:block;max-width:10rem;max-height:7.5rem}";

    /// <summary>Place d'une photo dans une cellule, en points d'écran.</summary>
    private const int PhotoWidth = 128;
    private const int PhotoHeight = 96;
    private const int PhotoMargin = 4;

    /// <summary>Un point d'écran dans l'unité des dessins d'Office.</summary>
    private const int OfficeUnit = 9525;

    private const string Drawing = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private const string SheetDrawing = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private const string OdsDrawing = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private const string OdsSize = "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0";
    private const string Link = "http://www.w3.org/1999/xlink";
    private const string Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string OfficeRelations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private const string OdsTable = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private const string OdsText = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private const string OdsStyle = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    private const string OdsNumber = "urn:oasis:names:tc:opendocument:xmlns:datastyle:1.0";
    private const string OdsFormat = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
    private const string OdsManifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
    private const string OdsType = "application/vnd.oasis.opendocument.spreadsheet";
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly DateOnly ExcelOrigin = new(1899, 12, 30);

    public static byte[] Write(Table table, TableFormat format) => format switch
    {
        TableFormat.Excel => WriteExcel(table),
        TableFormat.OpenDocument => WriteOpenDocument(table),
        TableFormat.Csv => WriteCsv(table),
        TableFormat.Html => Utf8.GetBytes(WriteHtml(table)),
        TableFormat.Text => Utf8.GetBytes(WriteText(table)),
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    // La marque UTF-8 au début permet à Excel d'afficher les accents.
    private static byte[] WriteCsv(Table table) =>
    [
        .. Encoding.UTF8.Preamble,
        .. Utf8.GetBytes(CsvFormat.Write(
            table.Rows.Select(row => (IReadOnlyList<string?>)[.. row.Select(Plain)]).Prepend([.. table.Headers]))),
    ];

    private static string WriteText(Table table)
    {
        var output = new StringBuilder().AppendLine(table.Title).AppendLine(new string('=', table.Title.Length));
        foreach (var row in table.Rows)
        {
            output.AppendLine();
            foreach (var (header, value) in table.Headers.Zip(row).Where(cell => cell.Second is not null))
            {
                output.Append(header).Append(" : ").AppendLine(Plain(value)!.ReplaceLineEndings("\n    "));
            }
        }

        return output.ToString();
    }

    private static string WriteHtml(Table table)
    {
        var body = new StringBuilder();
        AppendHtmlTable(body, table.Headers, table.Rows);
        return HtmlPage(table.Title, table.Language, body);
    }

    public static byte[] Encode(string text) => Utf8.GetBytes(text);

    /// <summary>Rend un texte inoffensif dans une page ou dans un attribut entre guillemets.</summary>
    public static string Html(string? text) => WebUtility.HtmlEncode(text ?? string.Empty).ReplaceLineEndings("<br>");

    /// <summary>Page autonome. Elle ne peut ni exécuter de script, ni charger un contenu extérieur.</summary>
    public static string HtmlPage(string title, string language, StringBuilder body) => $"""
        <!DOCTYPE html>
        <html lang="{Html(language)}">
        <head>
        <meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'">
        <meta name="viewport" content="width=device-width">
        <title>{Html(title)}</title>
        <style>{HtmlStyle}</style>
        </head>
        <body>
        <h1>{Html(title)}</h1>
        {body}</body>
        </html>

        """;

    public static void AppendHtmlTable(
        StringBuilder output, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows)
    {
        output.Append("<table>\n<thead><tr>");
        foreach (var header in headers)
        {
            output.Append(CultureInfo.InvariantCulture, $"<th scope=\"col\">{Html(header)}</th>");
        }

        output.Append("</tr></thead>\n<tbody>\n");
        foreach (var row in rows)
        {
            output.Append("<tr>");
            foreach (var value in row)
            {
                if (value is ResizedPhoto photo)
                {
                    output.Append("<td><img alt=\"\" src=\"data:image/jpeg;base64,").Append(Convert.ToBase64String(photo.Content)).Append("\"></td>");
                    continue;
                }

                output.Append(value is int or decimal ? "<td class=\"n\">" : "<td>").Append(Html(Plain(value))).Append("</td>");
            }

            output.Append("</tr>\n");
        }

        output.Append("</tbody>\n</table>\n");
    }

    /// <summary>Photos du tableau, avec le numéro de leur ligne. Les titres sont la ligne 0.</summary>
    private static List<(int Line, ResizedPhoto Photo)> PhotosIn(Table table) =>
        [.. table.Rows.Select((row, index) => (index + 1, row.Count > 0 ? row[0] as ResizedPhoto : null)).Where(entry => entry.Item2 is not null).Select(entry => (entry.Item1, entry.Item2!))];

    /// <summary>Taille affichée : la photo entière, sans être agrandie ni déformée.</summary>
    private static (int Width, int Height) Fit(ResizedPhoto photo)
    {
        var scale = Math.Min(1d, Math.Min((double)PhotoWidth / photo.Width, (double)PhotoHeight / photo.Height));
        return (Math.Max(1, (int)(photo.Width * scale)), Math.Max(1, (int)(photo.Height * scale)));
    }

    private static void AddPhoto(ZipArchive archive, string name, ResizedPhoto photo)
    {
        using var entry = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
        entry.Write(photo.Content);
    }

    private static byte[] WriteExcel(Table table) => Package(archive =>
    {
        var photos = PhotosIn(table);
        AddXml(archive, "[Content_Types].xml", xml =>
        {
            xml.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
            WriteElement(xml, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
            if (photos.Count > 0)
            {
                WriteElement(xml, "Default", ("Extension", "jpeg"), ("ContentType", "image/jpeg"));
            }

            foreach (var (part, type) in new[] { ("workbook", "sheet.main"), ("worksheets/sheet1", "worksheet"), ("styles", "styles") })
            {
                WriteElement(
                    xml, "Override", ("PartName", $"/xl/{part}.xml"), ("ContentType", $"application/vnd.openxmlformats-officedocument.spreadsheetml.{type}+xml"));
            }

            if (photos.Count > 0)
            {
                WriteElement(
                    xml, "Override", ("PartName", "/xl/drawings/drawing1.xml"), ("ContentType", "application/vnd.openxmlformats-officedocument.drawing+xml"));
            }
        });
        AddXml(archive, "_rels/.rels", xml => WriteRelations(xml, ("officeDocument", "xl/workbook.xml")));
        AddXml(archive, "xl/_rels/workbook.xml.rels", xml => WriteRelations(xml, ("worksheet", "worksheets/sheet1.xml"), ("styles", "styles.xml")));
        AddXml(archive, "xl/workbook.xml", xml =>
        {
            xml.WriteStartElement("workbook", Sheet);
            xml.WriteStartElement("sheets", Sheet);
            xml.WriteStartElement("sheet", Sheet);
            xml.WriteAttributeString("name", table.Title);
            xml.WriteAttributeString("sheetId", "1");
            xml.WriteAttributeString("r", "id", OfficeRelations, "r1");
        });

        // Styles 0 : normal, 1 : titre, 2 : date, 3 : texte sur plusieurs lignes.
        AddXml(archive, "xl/styles.xml", xml =>
        {
            xml.WriteStartElement("styleSheet", Sheet);
            xml.WriteRaw("""<fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="4"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" applyAlignment="1"><alignment vertical="top"/></xf><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/><xf numFmtId="14" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1" applyAlignment="1"><alignment vertical="top"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf></cellXfs>""");
        });
        AddXml(archive, "xl/worksheets/sheet1.xml", xml => WriteSheet(xml, table, photos.Count > 0));
        if (photos.Count > 0)
        {
            AddXml(archive, "xl/worksheets/_rels/sheet1.xml.rels", xml => WriteRelations(xml, ("drawing", "../drawings/drawing1.xml")));
            AddXml(archive, "xl/drawings/_rels/drawing1.xml.rels", xml => WriteRelations(
                xml, [.. photos.Select((_, index) => ("image", $"../media/photo{Number(index + 1)}.jpeg"))]));
            AddXml(archive, "xl/drawings/drawing1.xml", xml => WriteExcelPhotos(xml, photos));
            for (var index = 0; index < photos.Count; index++)
            {
                AddPhoto(archive, $"xl/media/photo{Number(index + 1)}.jpeg", photos[index].Photo);
            }
        }
    });

    /// <summary>Chaque photo tient dans sa cellule et la suit : un filtre ou un tri de la feuille garde la bonne photo.</summary>
    private static void WriteExcelPhotos(XmlWriter xml, List<(int Line, ResizedPhoto Photo)> photos)
    {
        void WriteCorner(string name, int line, int width, int height)
        {
            xml.WriteStartElement(name, SheetDrawing);
            xml.WriteElementString("col", SheetDrawing, "0");
            xml.WriteElementString("colOff", SheetDrawing, Number((PhotoMargin + width) * OfficeUnit));
            xml.WriteElementString("row", SheetDrawing, Number(line));
            xml.WriteElementString("rowOff", SheetDrawing, Number((PhotoMargin + height) * OfficeUnit));
            xml.WriteEndElement();
        }

        xml.WriteStartElement("xdr", "wsDr", SheetDrawing);
        xml.WriteAttributeString("xmlns", "a", null, Drawing);
        xml.WriteAttributeString("xmlns", "r", null, OfficeRelations);
        for (var index = 0; index < photos.Count; index++)
        {
            var (line, photo) = photos[index];
            var (width, height) = Fit(photo);
            var id = Number(index + 1);
            xml.WriteStartElement("twoCellAnchor", SheetDrawing);
            WriteCorner("from", line, 0, 0);
            WriteCorner("to", line, width, height);
            xml.WriteRaw($"""<xdr:pic><xdr:nvPicPr><xdr:cNvPr id="{id}" name="Photo {id}"/><xdr:cNvPicPr><a:picLocks noChangeAspect="1"/></xdr:cNvPicPr></xdr:nvPicPr><xdr:blipFill><a:blip r:embed="r{id}"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill><xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{Number(width * OfficeUnit)}" cy="{Number(height * OfficeUnit)}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic><xdr:clientData/>""");
            xml.WriteEndElement();
        }
    }

    private static void WriteSheet(XmlWriter xml, Table table, bool hasPhotos)
    {
        xml.WriteStartElement("worksheet", Sheet);
        xml.WriteStartElement("sheetViews", Sheet);
        xml.WriteStartElement("sheetView", Sheet);
        xml.WriteAttributeString("workbookViewId", "0");
        WriteElement(xml, "pane", ("ySplit", "1"), ("topLeftCell", "A2"), ("activePane", "bottomLeft"), ("state", "frozen"));
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteStartElement("cols", Sheet);
        WriteElement(xml, "col", ("min", "1"), ("max", Number(table.Headers.Count)), ("width", "20"), ("customWidth", "1"));
        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", Sheet);
        var line = 0;
        foreach (var row in table.Rows.Prepend(table.Headers))
        {
            line++;
            xml.WriteStartElement("row", Sheet);
            xml.WriteAttributeString("r", Number(line));
            if (row.Count > 0 && row[0] is ResizedPhoto)
            {
                // Une hauteur de ligne se donne en points d'imprimerie : 3 pour 4 points d'écran.
                xml.WriteAttributeString("ht", Number((PhotoHeight + (2 * PhotoMargin)) * 3 / 4));
                xml.WriteAttributeString("customHeight", "1");
            }

            for (var index = 0; index < row.Count; index++)
            {
                WriteExcelCell(xml, row[index], $"{ColumnName(index)}{Number(line)}", line == 1);
            }

            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        WriteElement(xml, "autoFilter", ("ref", $"A1:{ColumnName(table.Headers.Count - 1)}{Number(line)}"));
        if (hasPhotos)
        {
            xml.WriteStartElement("drawing", Sheet);
            xml.WriteAttributeString("r", "id", OfficeRelations, "r1");
            xml.WriteEndElement();
        }
    }

    private static void WriteExcelCell(XmlWriter xml, object? value, string reference, bool isHeader)
    {
        if (value is null or ResizedPhoto)
        {
            return;
        }

        // Excel n'a pas de date avant 1900 : elle reste alors un texte lisible.
        value = value is DateOnly { Year: <= 1900 } ? Plain(value) : value;
        xml.WriteStartElement("c", Sheet);
        xml.WriteAttributeString("r", reference);
        if (value is string text)
        {
            xml.WriteAttributeString("s", isHeader ? "1" : "3");
            xml.WriteAttributeString("t", "inlineStr");
            xml.WriteStartElement("is", Sheet);
            xml.WriteStartElement("t", Sheet);
            xml.WriteAttributeString("xml", "space", null, "preserve");
            xml.WriteString(Readable(text));
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        else
        {
            if (value is DateOnly)
            {
                xml.WriteAttributeString("s", "2");
            }

            xml.WriteElementString("v", Sheet, value is DateOnly date ? Number(date.DayNumber - ExcelOrigin.DayNumber) : Plain(value)!);
        }

        xml.WriteEndElement();
    }

    private static byte[] WriteOpenDocument(Table table) => Package(archive =>
    {
        var photos = PhotosIn(table);
        // Le type doit être le premier fichier, sans compression, pour être reconnu.
        using (var type = archive.CreateEntry("mimetype", CompressionLevel.NoCompression).Open())
        {
            type.Write(Encoding.ASCII.GetBytes(OdsType));
        }

        AddXml(archive, "META-INF/manifest.xml", xml =>
        {
            xml.WriteStartElement("manifest", "manifest", OdsManifest);
            xml.WriteAttributeString("version", OdsManifest, "1.3");
            foreach (var (path, type) in photos.Select(entry => (PictureName(entry.Line), "image/jpeg")).Prepend(("content.xml", "text/xml")).Prepend(("/", OdsType)))
            {
                xml.WriteStartElement("file-entry", OdsManifest);
                xml.WriteAttributeString("full-path", OdsManifest, path);
                xml.WriteAttributeString("media-type", OdsManifest, type);
                xml.WriteEndElement();
            }
        });
        AddXml(archive, "content.xml", xml =>
        {
            xml.WriteStartElement("office", "document-content", Office);
            xml.WriteAttributeString("xmlns", "table", null, OdsTable);
            xml.WriteAttributeString("xmlns", "text", null, OdsText);
            xml.WriteAttributeString("xmlns", "draw", null, OdsDrawing);
            xml.WriteAttributeString("xmlns", "svg", null, OdsSize);
            xml.WriteAttributeString("xmlns", "xlink", null, Link);
            xml.WriteAttributeString("version", Office, "1.3");
            xml.WriteRaw($"""<office:automatic-styles><number:date-style xmlns:number="{OdsNumber}" xmlns:style="{OdsStyle}" style:name="N1"><number:day number:style="long"/><number:text>.</number:text><number:month number:style="long"/><number:text>.</number:text><number:year number:style="long"/></number:date-style><style:style xmlns:style="{OdsStyle}" style:name="date" style:family="table-cell" style:data-style-name="N1"><style:table-cell-properties style:vertical-align="top"/></style:style><style:style xmlns:style="{OdsStyle}" style:name="haut" style:family="table-cell"><style:table-cell-properties style:vertical-align="top"/></style:style><style:style xmlns:style="{OdsStyle}" xmlns:fo="{OdsFormat}" style:name="titre" style:family="table-cell"><style:text-properties fo:font-weight="bold"/></style:style><style:style xmlns:style="{OdsStyle}" style:name="colonne-photo" style:family="table-column"><style:table-column-properties style:column-width="{Inches(PhotoWidth + (2 * PhotoMargin))}"/></style:style><style:style xmlns:style="{OdsStyle}" style:name="ligne-photo" style:family="table-row"><style:table-row-properties style:row-height="{Inches(PhotoHeight + (2 * PhotoMargin))}" style:use-optimal-row-height="false"/></style:style></office:automatic-styles>""");
            xml.WriteStartElement("body", Office);
            xml.WriteStartElement("spreadsheet", Office);
            xml.WriteStartElement("table", OdsTable);
            xml.WriteAttributeString("name", OdsTable, table.Title);
            var plainColumns = table.Headers.Count;
            if (photos.Count > 0)
            {
                plainColumns--;
                xml.WriteStartElement("table-column", OdsTable);
                xml.WriteAttributeString("style-name", OdsTable, "colonne-photo");
                xml.WriteEndElement();
            }

            if (plainColumns > 0)
            {
                xml.WriteStartElement("table-column", OdsTable);
                xml.WriteAttributeString("number-columns-repeated", OdsTable, Number(plainColumns));
                xml.WriteAttributeString("default-cell-style-name", OdsTable, "haut");
                xml.WriteEndElement();
            }

            var line = 0;
            foreach (var row in table.Rows.Prepend(table.Headers))
            {
                xml.WriteStartElement("table-row", OdsTable);
                if (row.Count > 0 && row[0] is ResizedPhoto)
                {
                    xml.WriteAttributeString("style-name", OdsTable, "ligne-photo");
                }

                foreach (var value in row)
                {
                    if (value is ResizedPhoto photo)
                    {
                        WriteOpenDocumentPhoto(xml, photo, PictureName(line));
                    }
                    else
                    {
                        WriteOpenDocumentCell(xml, value, line == 0);
                    }
                }

                xml.WriteEndElement();
                line++;
            }
        });
        foreach (var (line, photo) in photos)
        {
            AddPhoto(archive, PictureName(line), photo);
        }
    });

    private static string PictureName(int line) => $"Pictures/photo{Number(line)}.jpeg";

    private static string Inches(int points) => string.Create(CultureInfo.InvariantCulture, $"{points / 96d:0.####}in");

    private static void WriteOpenDocumentPhoto(XmlWriter xml, ResizedPhoto photo, string name)
    {
        var (width, height) = Fit(photo);
        xml.WriteStartElement("table-cell", OdsTable);
        xml.WriteStartElement("frame", OdsDrawing);
        xml.WriteAttributeString("width", OdsSize, Inches(width));
        xml.WriteAttributeString("height", OdsSize, Inches(height));
        xml.WriteAttributeString("x", OdsSize, Inches(PhotoMargin));
        xml.WriteAttributeString("y", OdsSize, Inches(PhotoMargin));
        xml.WriteStartElement("image", OdsDrawing);
        xml.WriteAttributeString("href", Link, name);
        xml.WriteAttributeString("type", Link, "simple");
        xml.WriteAttributeString("show", Link, "embed");
        xml.WriteAttributeString("actuate", Link, "onLoad");
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteOpenDocumentCell(XmlWriter xml, object? value, bool isHeader)
    {
        xml.WriteStartElement("table-cell", OdsTable);
        if (isHeader || value is DateOnly)
        {
            xml.WriteAttributeString("style-name", OdsTable, isHeader ? "titre" : "date");
        }

        var (type, attribute) = value switch
        {
            null => (null, null),
            DateOnly => ("date", "date-value"),
            string => ("string", null),
            _ => ("float", "value"),
        };
        if (type is not null)
        {
            xml.WriteAttributeString("value-type", Office, type);
        }

        if (attribute is not null)
        {
            xml.WriteAttributeString(attribute, Office, Plain(value));
        }

        foreach (var paragraph in value is null ? [] : Readable(Plain(value)!).ReplaceLineEndings("\n").Split('\n'))
        {
            xml.WriteElementString("p", OdsText, paragraph);
        }

        xml.WriteEndElement();
    }

    private static byte[] Package(Action<ZipArchive> fill)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            fill(archive);
        }

        return output.ToArray();
    }

    private static void AddXml(ZipArchive archive, string name, Action<XmlWriter> fill)
    {
        using var entry = archive.CreateEntry(name).Open();
        using var xml = XmlWriter.Create(entry, new XmlWriterSettings { Encoding = Utf8 });
        xml.WriteStartDocument(standalone: true);
        fill(xml);
        xml.WriteEndDocument();
    }

    private static void WriteRelations(XmlWriter xml, params (string Type, string Target)[] relations)
    {
        xml.WriteStartElement("Relationships", Relations);
        for (var index = 0; index < relations.Length; index++)
        {
            WriteElement(
                xml, "Relationship", ("Id", $"r{Number(index + 1)}"), ("Type", $"{OfficeRelations}/{relations[index].Type}"), ("Target", relations[index].Target));
        }
    }

    private static void WriteElement(XmlWriter xml, string name, params (string Name, string Value)[] attributes)
    {
        xml.WriteStartElement(name);
        foreach (var (attribute, value) in attributes)
        {
            xml.WriteAttributeString(attribute, value);
        }

        xml.WriteEndElement();
    }

    public static string? Plain(object? value) => value switch
    {
        null => null,
        string text => text,
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new ArgumentException("Type de cellule inconnu.", nameof(value)),
    };

    /// <summary>Retire ce qu'un fichier XML interdit, comme les caractères de contrôle.</summary>
    private static string Readable(string text)
    {
        var clean = string.Concat(text.EnumerateRunes().Where(rune => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)));
        return clean.Length <= MaxCellText ? clean : clean[..(char.IsHighSurrogate(clean[MaxCellText - 1]) ? MaxCellText - 1 : MaxCellText)];
    }

    private static string ColumnName(int index) =>
        index < 26 ? ((char)('A' + index)).ToString() : ColumnName((index / 26) - 1) + ColumnName(index % 26);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
