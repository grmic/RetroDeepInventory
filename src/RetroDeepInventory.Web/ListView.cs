using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;

namespace RetroDeepInventory.Web;

/// <summary>Vue choisie par la personne et ses colonnes, gardées dans son navigateur.</summary>
internal static class ListView
{
    public const string Path = "/affichage";
    public const string Table = "liste";
    public const string Cards = "fiches";
    public const string Sort = "tri";

    /// <summary>Case de la photo principale. Ce n'est pas une donnée de la fiche : elle ne se trie pas.</summary>
    public const string Photo = "Photo";

    private const string ViewCookie = "__Host-vue";
    private const char Separator = '.';

    private static readonly CookieOptions Lasting = new()
    {
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        MaxAge = TimeSpan.FromDays(365),
    };

    public static bool ShowsTable(HttpContext context) => context.Request.Cookies[ViewCookie] == Table;

    /// <summary>Colonnes possibles pour ce compte. Une donnée personnelle qu'il ne voit pas n'a pas de colonne vide.</summary>
    public static IReadOnlyList<TableColumn> ColumnsFor(HardwareKind kind, bool seesPersonalData) =>
        [.. TableColumns.Usual(kind).Union(TableColumns.For(kind)).Where(column => seesPersonalData || TableColumns.GroupOf(column) is null)];

    /// <summary>Colonnes à montrer. Le nom vient toujours en premier, et une colonne inconnue est ignorée.</summary>
    public static IReadOnlyList<TableColumn> Chosen(HttpContext context, HardwareKind kind, bool seesPersonalData)
    {
        var known = ColumnsFor(kind, seesPersonalData);
        var kept = context.Request.Cookies[ColumnCookie(kind)]?.Split(Separator)
            .Select(name => Enum.TryParse<TableColumn>(name, out var column) ? column : TableColumn.Name)
            .ToHashSet();
        return [.. known.Where(column => column == TableColumn.Name || (kept ?? [.. TableColumns.Usual(kind)]).Contains(column))];
    }

    /// <summary>Photo principale devant le nom, si elle est choisie.</summary>
    public static bool ShowsPhoto(HttpContext context, HardwareKind kind) =>
        context.Request.Cookies[ColumnCookie(kind)]?.Split(Separator).Contains(Photo) == true;

    /// <summary>Colonne de tri demandée et son sens. Une colonne inconnue ou cachée donne le nom.</summary>
    public static (TableColumn Column, bool IsDescending) SortOf(string? text, IReadOnlyList<TableColumn> columns) =>
        (Enum.TryParse<TableColumn>(text?.TrimStart('-'), out var column) && columns.Contains(column) ? column : TableColumn.Name, text is ['-', ..]);

    /// <summary>Sans tri demandé, les lignes gardent leur ordre : par nom, ou celui de la requête.</summary>
    public static IReadOnlyList<TableRow> Arrange(IReadOnlyList<TableRow> rows, string? sort, IReadOnlyList<TableColumn> columns)
    {
        if (string.IsNullOrEmpty(sort))
        {
            return rows;
        }

        var (column, isDescending) = SortOf(sort, columns);
        return [.. isDescending ? rows.OrderByDescending(row => row.Cells[column], TableCells.OrderOf(column)) : rows.OrderBy(row => row.Cells[column], TableCells.OrderOf(column))];
    }

    public static void Keep(HttpContext context, IFormCollection form)
    {
        var view = form["vue"].ToString();
        if (view is Table or Cards)
        {
            context.Response.Cookies.Append(ViewCookie, view, Lasting);
        }

        if (!Enum.TryParse<HardwareKind>(form["genre"], out var kind) || !Enum.IsDefined(kind))
        {
            return;
        }

        if (form.ContainsKey("defaut"))
        {
            context.Response.Cookies.Delete(ColumnCookie(kind), Lasting);
            return;
        }

        var chosen = TableColumns.For(kind).Where(column => form["colonnes"].Contains(column.ToString())).Prepend(TableColumn.Name).Distinct()
            .Select(column => column.ToString());
        chosen = form["colonnes"].Contains(Photo) ? chosen.Prepend(Photo) : chosen;
        context.Response.Cookies.Append(ColumnCookie(kind), string.Join(Separator, chosen), Lasting);
    }

    private static string ColumnCookie(HardwareKind kind) => $"__Host-colonnes-{kind}";
}
