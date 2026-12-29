using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace RetroDeepInventory.Application.Exchange;

/// <summary>Un fichier Office ou LibreOffice est un zip de fichiers XML et d'images.</summary>
internal static class OfficeFile
{
    public const string Relations = "http://schemas.openxmlformats.org/package/2006/relationships";
    public const string OfficeRelations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Limite d'une cellule Excel.</summary>
    private const int MaxText = 32_767;
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static byte[] Package(Action<ZipArchive> fill)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            fill(archive);
        }

        return output.ToArray();
    }

    public static void AddXml(ZipArchive archive, string name, Action<XmlWriter> fill)
    {
        using var entry = archive.CreateEntry(name).Open();
        using var xml = XmlWriter.Create(entry, new XmlWriterSettings { Encoding = Utf8 });
        xml.WriteStartDocument(standalone: true);
        fill(xml);
        xml.WriteEndDocument();
    }

    /// <param name="archive">Fichier Office ou LibreOffice.</param>
    /// <param name="name">Emplacement dans ce fichier.</param>
    /// <param name="content">XML complet, sans déclaration.</param>
    public static void AddRawXml(ZipArchive archive, string name, string content)
    {
        using var entry = archive.CreateEntry(name).Open();
        entry.Write(Utf8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" + content));
    }

    public static void WriteRelations(XmlWriter xml, params (string Type, string Target)[] relations)
    {
        xml.WriteStartElement("Relationships", Relations);
        for (var index = 0; index < relations.Length; index++)
        {
            WriteElement(
                xml, "Relationship", ("Id", $"r{Number(index + 1)}"), ("Type", $"{OfficeRelations}/{relations[index].Type}"), ("Target", relations[index].Target));
        }
    }

    public static void WriteElement(XmlWriter xml, string name, params (string Name, string Value)[] attributes)
    {
        xml.WriteStartElement(name);
        foreach (var (attribute, value) in attributes)
        {
            xml.WriteAttributeString(attribute, value);
        }

        xml.WriteEndElement();
    }

    /// <summary>Retire ce qu'un fichier XML interdit, comme les caractères de contrôle.</summary>
    public static string Readable(string text)
    {
        var clean = string.Concat(text.EnumerateRunes().Where(rune => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)));
        return clean.Length <= MaxText ? clean : clean[..(char.IsHighSurrogate(clean[MaxText - 1]) ? MaxText - 1 : MaxText)];
    }

    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Le type doit être le premier fichier, sans compression, pour être reconnu.</summary>
    public static void AddOpenDocumentType(ZipArchive archive, string type) => AddPicture(archive, "mimetype", Encoding.ASCII.GetBytes(type));

    /// <summary>Une image est déjà compressée.</summary>
    public static void AddPicture(ZipArchive archive, string name, byte[] content)
    {
        using var entry = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
        entry.Write(content);
    }
}
