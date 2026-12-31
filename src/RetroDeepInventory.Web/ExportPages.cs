using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.Web.Ai;
using RetroDeepInventory.Web.Components;

namespace RetroDeepInventory.Web;

/// <summary>Fichiers à télécharger. Un compte n'exporte que ce qu'il peut lire : sans les données personnelles si son rôle les cache.</summary>
internal static class ExportPages
{
    public const string Format = "fichier";
    public const string Columns = "colonnes";
    public const string AllColumns = "toutes";
    public const string ShownColumns = "liste";
    public const string WithoutPersonalData = "sans-personnel";
    public const string IncludesPersonal = "fiches-personnelles";
    public const string Photos = "photos";
    private const string Path = "/exporter";

    public static string ListPath(string page) => Path + page;

    public static string RecordPath(Guid id) => $"/fiche/{id}{Path}";

    public static void Map(WebApplication site)
    {
        foreach (var (kind, page) in CollectionPage.Paths)
        {
            site.MapGet(ListPath(page), (HttpContext context, ICollectionReader reader, ITableExchange tables) =>
                WriteListAsync(kind, context, reader, tables)).RequireAuthorization(nameof(AccountRights.Export));
        }

        site.MapGet("/fiche/{id:guid}" + Path, WriteRecordAsync).RequireAuthorization(nameof(AccountRights.Export));
    }

    private static async Task<IResult> WriteListAsync(HardwareKind kind, HttpContext context, ICollectionReader reader, ITableExchange tables)
    {
        var query = context.Request.Query;
        if (FormatIn(query, TableFiles.Formats) is not { } format)
        {
            return Results.BadRequest();
        }

        // Les critères gardent leur sens : seules les colonnes personnelles sont retirées, après la recherche.
        var seesPersonalData = Session.Current(context)!.SeesPersonalData;
        var possible = query[Columns] == ShownColumns
            ? ListView.Chosen(context, kind, seesPersonalData)
            : ListView.ColumnsFor(kind, seesPersonalData);
        var columns = possible.Where(column => !query.ContainsKey(WithoutPersonalData) || TableColumns.GroupOf(column) is null).ToList();
        HardwareFilter filter;
        try
        {
            filter = FilterAddress.Read(query, kind, seesPersonalData);
        }
        catch (QueryException)
        {
            return Results.BadRequest();
        }

        var includesSold = query[FilterAddress.Sold] == "true" || filter.IncludesSold;
        var texts = TableLabels.For(kind);
        var rows = await reader.ListAsync(kind, filter, includesSold, seesPersonalData, texts, context.RequestAborted);
        if (query.ContainsKey(WithoutPersonalData) || !query.ContainsKey(IncludesPersonal))
        {
            rows = [.. rows.Where(row => !row.IsPersonal)];
        }

        using var content = new MemoryStream();

        // La photo est redessinée, sans lieu de prise de vue. Un compte qui lit seulement la voit déjà sur le site.
        await tables.WriteRowsAsync(
            content, ListView.Arrange(rows, query[ListView.Sort], possible), columns, format, texts, query[Photos] == "true", context.RequestAborted);
        return File(content, $"{texts.Title}-{DateTime.Today:yyyy-MM-dd}", format);
    }

    private static async Task<IResult> WriteRecordAsync(Guid id, HttpContext context, ICollectionReader reader, ITableExchange tables)
    {
        var query = context.Request.Query;
        if (FormatIn(query, TableFiles.RecordFormats) is not { } format)
        {
            return Results.BadRequest();
        }

        // Une photo d'origine peut contenir un lieu de prise de vue : sans les données personnelles, le fichier n'a pas de photo.
        var seesPersonalData = Session.Current(context)!.SeesPersonalData;
        if (await reader.ReadDraftAsync(id, seesPersonalData, context.RequestAborted) is not { } draft)
        {
            return Results.NotFound();
        }

        if (draft.IsPersonal && query.ContainsKey(WithoutPersonalData))
        {
            return Results.BadRequest();
        }

        using var content = new MemoryStream();
        await tables.WriteRecordAsync(
            content,
            new RecordRequest(
                id, format, !seesPersonalData || query.ContainsKey(WithoutPersonalData), TableLabels.For(draft.Kind), TableLabels.ForRecord(draft.Kind)),
            context.RequestAborted);
        return File(content, draft.Name, format);
    }

    private static TableFormat? FormatIn(IQueryCollection query, IReadOnlyList<TableFormat> allowed) =>
        Enum.TryParse<TableFormat>(query[Format], out var format) && allowed.Contains(format) ? format : null;

    // Toujours un téléchargement : une page HTML exportée ne s'ouvre jamais au nom de ce site.
    private static IResult File(MemoryStream content, string? title, TableFormat format) => Results.File(
        content.ToArray(),
        format switch
        {
            TableFormat.Excel => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            TableFormat.OpenDocument => "application/vnd.oasis.opendocument.spreadsheet",
            TableFormat.Csv => "text/csv; charset=utf-8",
            TableFormat.Html => "text/html; charset=utf-8",
            TableFormat.Pdf => "application/pdf",
            _ => "text/plain; charset=utf-8",
        },
        TableFiles.NameOf(title, format));
}
