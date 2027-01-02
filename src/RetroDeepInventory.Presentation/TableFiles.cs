using RetroDeepInventory.Application.Exchange.Tables;

namespace RetroDeepInventory.Presentation;

/// <summary>Formats des fichiers exportés : leur nom à l'écran et leur extension.</summary>
public static class TableFiles
{
    public static IReadOnlyList<TableFormat> Formats { get; } =
        [TableFormat.Excel, TableFormat.OpenDocument, TableFormat.Csv, TableFormat.Html, TableFormat.Text];

    /// <summary>Formats qui contiennent plusieurs tableaux dans un seul fichier.</summary>
    public static IReadOnlyList<TableFormat> CombinedFormats { get; } = [TableFormat.Excel, TableFormat.OpenDocument, TableFormat.Html];

    /// <summary>Une fiche a aussi le PDF, et les formats qui la contiennent entière viennent en premier.</summary>
    public static IReadOnlyList<TableFormat> RecordFormats { get; } =
        [TableFormat.Pdf, TableFormat.Html, TableFormat.Text, TableFormat.Excel, TableFormat.OpenDocument, TableFormat.Csv];

    public static string LabelOf(TableFormat format) => Texts.Get(format switch
    {
        TableFormat.Excel => "Table_Excel",
        TableFormat.OpenDocument => "Table_OpenDocument",
        TableFormat.Csv => "Table_Csv",
        TableFormat.Html => "Table_Html",
        TableFormat.Pdf => "Record_Pdf",
        _ => "Table_Text",
    });

    /// <summary>Nom de fichier accepté par les trois systèmes, même si la fiche s'appelle « 1/2 ».</summary>
    public static string NameOf(string? title, TableFormat format)
    {
        var name = string.Concat((title ?? string.Empty).Select(letter => char.IsControl(letter) || "\\/:*?\"<>|".Contains(letter) ? '_' : letter))
            .Trim(' ', '.');
        return $"{(name.Length > 0 ? name : "export")}.{ExtensionOf(format)}";
    }

    private static string ExtensionOf(TableFormat format) => format switch
    {
        TableFormat.Excel => "xlsx",
        TableFormat.OpenDocument => "ods",
        TableFormat.Csv => "csv",
        TableFormat.Html => "html",
        TableFormat.Pdf => "pdf",
        _ => "txt",
    };
}
