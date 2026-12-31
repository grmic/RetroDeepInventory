using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Labels;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.Web.Ai;
using RetroDeepInventory.Web.Components;

namespace RetroDeepInventory.Web;

/// <summary>Étiquettes avec un code QR : pour la liste affichée, ou pour une fiche.</summary>
internal static class LabelPages
{
    public const string Format = "fichier";
    public const string Sheet = "planche";
    public const string First = "premiere";
    public const string Address = "adresse";
    private const string Path = "/etiquettes";

    public static string ListPath(string page) => Path + page;

    public static string RecordPath(Guid id) => $"/fiche/{id}{Path}";

    public static void Map(WebApplication site)
    {
        foreach (var (kind, page) in CollectionPage.Paths)
        {
            site.MapGet(ListPath(page), async (HttpContext context, ICollectionReader reader) =>
            {
                HardwareFilter filter;
                try
                {
                    filter = FilterAddress.Read(context.Request.Query, kind, Session.Current(context)!.SeesPersonalData);
                }
                catch (QueryException)
                {
                    return Results.BadRequest();
                }

                // L'étiquette d'une fiche personnelle se demande depuis cette fiche.
                return Write(context, ListView.Arrange(
                    [.. (await ListAsync(kind, filter, context.Request.Query[FilterAddress.Sold] == "true" || filter.IncludesSold, context, reader)).Where(row => !row.IsPersonal)],
                    context.Request.Query[ListView.Sort],
                    ListView.ColumnsFor(kind, Session.Current(context)!.SeesPersonalData)));
            }).RequireAuthorization(nameof(AccountRights.Export));
        }

        site.MapGet("/fiche/{id:guid}" + Path, async (Guid id, HttpContext context, ICollectionReader reader) =>
            await reader.ReadDraftAsync(id, Session.Current(context)!.SeesPersonalData, context.RequestAborted) is { } draft
                ? Write(context, [.. (await ListAsync(draft.Kind, HardwareFilter.Empty, includesSold: true, context, reader)).Where(row => row.Id == id)])
                : Results.NotFound()).RequireAuthorization(nameof(AccountRights.Export));
    }

    private static Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, HttpContext context, ICollectionReader reader) =>
        reader.ListAsync(kind, filter, includesSold, Session.Current(context)!.SeesPersonalData, TableLabels.For(kind), context.RequestAborted);

    private static IResult Write(HttpContext context, IReadOnlyList<TableRow> rows)
    {
        var query = context.Request.Query;
        if (!Enum.TryParse<LabelFormat>(query[Format], out var format) || !Enum.IsDefined(format)
            || LabelSheet.All.FirstOrDefault(sheet => sheet.Key == query[Sheet]) is not { } sheet
            || !int.TryParse(query[First], NumberStyles.None, CultureInfo.InvariantCulture, out var first) || first < 1
            || LabelFiles.ReadAddress(query[Address]) is not { } server)
        {
            return Results.BadRequest();
        }

        context.RequestServices.GetRequiredService<IAuditLog>().Write(AuditAction.LabelsExported, null, rows.Count.ToString(CultureInfo.InvariantCulture));
        return Results.File(
            LabelDocument.Write([.. rows.Select(row => LabelFiles.For(row, server))], sheet, format, Math.Min(first, sheet.PerPage)),
            format == LabelFormat.Word ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document" : "application/vnd.oasis.opendocument.text",
            LabelFiles.NameOf(format));
    }
}
