using System.Globalization;
using System.Net;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Labels;

namespace RetroDeepInventory.Presentation;

/// <summary>Étiquettes : leur texte, leur adresse et le nom de leur fichier. Commun au logiciel et au navigateur.</summary>
public static class LabelFiles
{
    public static Label For(TableRow row, Uri server)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new Label(row.Cells[TableColumn.Name] as string ?? string.Empty, DetailOf(row), new Uri(server, $"/fiche/{row.Id}"));
    }

    /// <summary>Édition d'un ouvrage, fabricant ou éditeur, plate-forme d'un logiciel et année. Aucune donnée personnelle.</summary>
    public static string? DetailOf(TableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return string.Join(" · ", new[] { TableColumn.Edition, TableColumn.Manufacturer, TableColumn.Platform, TableColumn.Year }
            .Select(column => Convert.ToString(row.Cells.GetValueOrDefault(column), CultureInfo.CurrentCulture))
            .Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    /// <summary>Le nom de l'ordinateur, plutôt que son adresse IP : une étiquette collée doit rester valable quand la box change les adresses.</summary>
    public static string DefaultAddress(int port)
    {
        var name = Environment.MachineName.ToLowerInvariant();
        return Uri.CheckHostName(name) == UriHostNameType.Dns ? $"https://{name}.local:{port}" : $"https://localhost:{port}";
    }

    /// <summary>L'adresse ouverte dans le navigateur convient, sauf une adresse IP ou « localhost ».</summary>
    public static string DefaultAddress(string host, int port) =>
        IPAddress.TryParse(host.Trim('[', ']'), out _) || host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || Uri.CheckHostName(host) != UriHostNameType.Dns
            ? DefaultAddress(port)
            : $"https://{host}:{port}";

    public static Uri? ReadAddress(string? text) =>
        text is { Length: < 200 } && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var address) && address.Scheme is "https" or "http" && address.UserInfo.Length == 0
            ? address
            : null;

    public static string LabelOf(LabelFormat format) => Texts.Get(format == LabelFormat.Word ? "Labels_Word" : "Labels_OpenDocument");

    public static string LabelOf(LabelSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return Texts.Format("Labels_SheetName", sheet.PerPage, sheet.Width, sheet.Height, sheet.Key);
    }

    public static string NameOf(LabelFormat format) =>
        $"{Texts.Get("Labels_FileName")}-{DateTime.Today:yyyy-MM-dd}.{(format == LabelFormat.Word ? "docx" : "odt")}";
}
