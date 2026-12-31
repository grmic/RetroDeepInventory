using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.Web.Components;

namespace RetroDeepInventory.Web.Ai;

/// <summary>Formulaires de la recherche et du dialogue avec l'IA.</summary>
internal static class AiPages
{
    public const string SearchPath = "/recherche";
    public const string RequestPath = "/demande";

    public static string ChatPath(Guid itemId) => $"/fiche/{itemId}/discussion";

    public static string AddressOf(AiRequest request) => $"{RequestPath}/{request.Id}";

    public static void Map(WebApplication site)
    {
        site.MapPost(SearchPath, SearchAsync);
        site.MapPost($"{RequestPath}/{{id}}/arreter", async (string id, IFormCollection _, AiDesk desk, HttpContext context) =>
        {
            if (desk.Find(Session.Current(context)!, id) is { } request)
            {
                await request.Stop.CancelAsync();
            }

            return Results.LocalRedirect($"{RequestPath}/{Uri.EscapeDataString(id)}");
        });
        site.MapPost("/fiche/{id:guid}/discussion", AskAsync).RequireAuthorization(nameof(AccountRights.TalkToAi));
        site.MapPost("/fiche/{id:guid}/discussion/{conversation:guid}/renommer", (Guid id, Guid conversation, IFormCollection form, AiDesk desk, HttpContext context) =>
            ChangeAsync(id, conversation, desk, context, async chats =>
            {
                if (form["titre"].ToString().Trim() is { Length: > 0 } title)
                {
                    await chats.RenameAsync(conversation, title);
                }

                return $"{ChatPath(id)}/{conversation}";
            })).RequireAuthorization(nameof(AccountRights.TalkToAi));
        site.MapPost("/fiche/{id:guid}/discussion/{conversation:guid}/supprimer", (Guid id, Guid conversation, IFormCollection _, AiDesk desk, HttpContext context) =>
            ChangeAsync(id, conversation, desk, context, async chats =>
            {
                await chats.DeleteAsync(conversation);
                return ChatPath(id);
            })).RequireAuthorization(nameof(AccountRights.TalkToAi));
    }

    private static IResult SearchAsync(IFormCollection form, AiDesk desk, HttpContext context)
    {
        var (kind, page) = CollectionPage.Paths.FirstOrDefault(entry => entry.Path == form["page"], CollectionPage.Paths[0]);
        var includesSold = form["vendus"] == "true";
        var text = form["mots"].ToString().Trim();
        if (CollectionQuery.IsQuery(text))
        {
            return Results.LocalRedirect(AddressOf(text, kind, page, includesSold, Session.Current(context)!.SeesPersonalData));
        }

        text = text[..Math.Min(text.Length, CollectionPage.MaxSearchLength)];
        return Results.LocalRedirect(form["avec"] == "ia" && desk.CanSearch(Session.Current(context)!) && text.Length > 0
            ? AddressOf(desk.Search(Session.Current(context)!, kind, text, page, includesSold))
            : FilterAddress.Write(page, new HardwareFilter { Words = text.Length > 0 ? text : null }, null, includesSold));
    }

    /// <summary>L'adresse garde la requête sous une forme commune à toutes les langues : un favori marche aussi en anglais.</summary>
    private static string AddressOf(string query, HardwareKind kind, string page, bool includesSold, bool seesPersonalData)
    {
        try
        {
            return FilterAddress.Write(page, CollectionQuery.Read(query, kind, QueryLabels.Words, seesPersonalData), null, includesSold);
        }
        catch (QueryException)
        {
            // Un caractère de trop suffit pour dire que la requête est trop longue.
            return FilterAddress.WriteRefused(page, query[..Math.Min(query.Length, CollectionQuery.MaxLength + 2)], includesSold);
        }
    }

    private static async Task<IResult> AskAsync(
        Guid id, IFormCollection form, AiDesk desk, ICollectionReader reader, HttpContext context, CancellationToken cancellationToken)
    {
        var account = Session.Current(context)!;
        if (await reader.ReadDraftAsync(id, account.SeesPersonalData, cancellationToken) is not { } record)
        {
            return Results.NotFound();
        }

        // Une conversation inconnue ou d'une autre fiche en commence une nouvelle.
        var known = await desk.ChatsOf(account).ListAsync(id, cancellationToken);
        var conversation = known.FirstOrDefault(entry => entry.Id.ToString() == form["conversation"])?.Id;
        var question = int.TryParse(form["panne"], out var fault) && fault >= 0 && fault < record.Faults.Count
            ? QuestionAbout(record.Faults[fault])
            : form["question"].ToString().ReplaceLineEndings("\n").Trim();
        question = question[..Math.Min(question.Length, ChatRequest.MaxQuestionLength)];
        return Results.LocalRedirect(desk.HasModel && question.Length > 0
            ? AddressOf(desk.Ask(account, record, conversation, question, form["wikipedia"] == "oui", form["internet"] == "oui", ChatPath(id)))
            : conversation is null ? ChatPath(id) : $"{ChatPath(id)}/{conversation}");
    }

    private static string QuestionAbout(FaultDraft fault)
    {
        var question = Texts.Format("Chat_FaultQuestion", fault.Problem?.Trim() ?? string.Empty);
        return string.IsNullOrWhiteSpace(fault.Attempts) ? question : $"{question}\n{Texts.Format("Chat_FaultAttempts", fault.Attempts.Trim())}";
    }

    private static async Task<IResult> ChangeAsync(
        Guid itemId, Guid conversationId, AiDesk desk, HttpContext context, Func<IChatService, Task<string>> change)
    {
        var chats = desk.ChatsOf(Session.Current(context)!);
        return (await chats.ListAsync(itemId)).Any(entry => entry.Id == conversationId)
            ? Results.LocalRedirect(await change(chats))
            : Results.NotFound();
    }
}
