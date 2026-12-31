using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.Web.Ai;
using RetroDeepInventory.Web.Components;

namespace RetroDeepInventory.Web;

/// <summary>Requêtes gardées. Tous les comptes s'en servent, et ceux qui modifient les fiches les changent.</summary>
internal static class SavedQueryPages
{
    public const string Path = "/requetes";
    public const string Outcome = "gardee";
    public const string Name = "nom";

    public static void Map(WebApplication site)
    {
        site.MapPost(Path, SaveAsync).RequireAuthorization(nameof(AccountRights.Edit));
        site.MapPost($"{Path}/{{id:guid}}/supprimer", async (Guid id, IFormCollection form, ISavedQueries queries, CancellationToken cancellationToken) =>
        {
            await queries.DeleteAsync(id, cancellationToken);
            return Results.LocalRedirect(Site.SafeReturn(form["retour"]));
        }).RequireAuthorization(nameof(AccountRights.Edit));
    }

    private static async Task<IResult> SaveAsync(IFormCollection form, ISavedQueries queries, HttpContext context, CancellationToken cancellationToken)
    {
        var (kind, page) = CollectionPage.Paths.FirstOrDefault(entry => entry.Path == form["page"], CollectionPage.Paths[0]);
        try
        {
            var filter = CollectionQuery.Read(form["requete"].ToString(), kind, QueryLabels.Words, Session.Current(context)!.SeesPersonalData);
            var name = form[Name].ToString();
            var outcome = await queries.SaveAsync(name, filter, cancellationToken);
            var address = FilterAddress.Write(page, filter, null, form["vendus"] == "true");
            return Results.LocalRedirect(address + (address.Contains('?', StringComparison.Ordinal) ? "&" : "?")
                + QueryString.Create([KeyValuePair.Create(Outcome, (string?)outcome.ToString()), KeyValuePair.Create(Name, (string?)name[..Math.Min(name.Length, 100)])]).Value![1..]);
        }
        catch (QueryException)
        {
            return Results.BadRequest();
        }
    }
}
