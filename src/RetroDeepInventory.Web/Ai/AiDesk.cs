using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;
using RetroDeepInventory.Presentation;
using RetroDeepInventory.Web.Editing;

namespace RetroDeepInventory.Web.Ai;

/// <summary>Reçoit les demandes à l'IA et à Internet, et les suit jusqu'à leur fin.</summary>
internal sealed partial class AiDesk(
    INaturalSearch search, FactFinder finder, IChatService chats, TemporaryChats temporary, AppSettings settings, TimeProvider clock,
    ILogger<AiDesk> logger)
{
    /// <summary>Au-delà, la plus ancienne demande du compte s'arrête : personne ne peut occuper l'IA sans fin.</summary>
    private const int MaxRunning = 2;
    private const int MaxKept = 10;
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan Kept = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<Guid, AiRequest> _requests = [];

    public bool HasModel => settings.Ai is not null;

    public bool CanSearch(Account account) => HasModel && account.Can(AccountRights.SearchWithAi);

    public bool CanSearchWeb => settings.CanSearchWeb;

    public bool AllowsInternet => settings.AllowsInternet;

    public bool SendsPhoto => settings.SendsPhoto;

    /// <summary>Un compte qui ne modifie pas la base garde ses conversations hors d'elle.</summary>
    public IChatService ChatsOf(Account account) => account.Can(AccountRights.Edit) ? chats : temporary.For(account.Id);

    /// <returns><see langword="null"/> si la demande a expiré ou vient d'un autre compte.</returns>
    public AiRequest? Find(Account account, string? id) =>
        Guid.TryParse(id, out var key) && _requests.TryGetValue(key, out var request) && request.AccountId == account.Id ? request : null;

    /// <param name="account">Compte qui cherche.</param>
    /// <param name="kind">Partie de la collection.</param>
    /// <param name="sentence">Phrase à comprendre.</param>
    /// <param name="page">Page de la liste.</param>
    /// <param name="includesSold">La liste montre aussi les objets vendus.</param>
    public AiRequest Search(Account account, HardwareKind kind, string sentence, string page, bool includesSold)
    {
        var request = new AiRequest(account.Id, FilterAddress.Write(page, new HardwareFilter { Words = sentence }, null, includesSold)) { Question = sentence };
        return Start(request, isAi: true, async cancellationToken =>
        {
            var filter = await search.UnderstandAsync(kind, sentence, settings.Ai!, account.SeesPersonalData, cancellationToken);
            if (filter == HardwareFilter.Empty)
            {
                request.GoBack(Texts.Get("Search_NotUnderstood"));
                return;
            }

            request.Next = FilterAddress.Write(page, filter, sentence, includesSold);
        });
    }

    /// <param name="account">Compte qui remplit la fiche.</param>
    /// <param name="query">Objet à décrire.</param>
    /// <param name="values">Saisie en cours.</param>
    /// <param name="page">Page de la fiche.</param>
    /// <param name="isAi">L'IA répond, au lieu de l'application seule.</param>
    /// <param name="choice">Articles déjà trouvés, et celui à lire.</param>
    /// <param name="preparePhoto">Rend la photo à montrer à l'IA.</param>
    public AiRequest Fill(
        Account account, FactQuery query, FormValues values, string page, bool isAi, (IReadOnlyList<WebPage> Pages, WebPage Page)? choice = null,
        Func<CancellationToken, Task<byte[]?>>? preparePhoto = null)
    {
        var request = new AiRequest(account.Id, page) { Values = values, Step = isAi ? "Fill_Thinking" : "Fill_Searching" };
        return Start(request, isAi, async cancellationToken =>
        {
            var found = request.Finding = isAi ? await finder.FromAiAsync(settings.Ai!, query, preparePhoto, cancellationToken)
                : choice is { } chosen ? await finder.FromPageAsync(query, chosen.Pages, chosen.Page, cancellationToken)
                : await finder.FromWebAsync(query, cancellationToken);
            request.GoBack(isAi
                ? LookupLabels.DescribeAi(found)
                : Texts.Get(found.Sheet is not null ? "Fill_Check" : found.Pages.Count == 0 ? "Fill_NoPage" : "Fill_ChoosePage"));
        });
    }

    /// <param name="account">Compte qui parle avec l'IA.</param>
    /// <param name="record">Fiche, déjà limitée à ce que le compte peut voir.</param>
    /// <param name="conversationId">Conversation à poursuivre, ou <see langword="null"/>.</param>
    /// <param name="question">Texte de la personne.</param>
    /// <param name="readsWikipedia">La personne accepte la lecture d'un article.</param>
    /// <param name="searchesWeb">La personne accepte une recherche sur Internet.</param>
    /// <param name="page">Page des conversations de cette fiche.</param>
    public AiRequest Ask(Account account, HardwareDraft record, Guid? conversationId, string question, bool readsWikipedia, bool searchesWeb, string page)
    {
        var request = new AiRequest(account.Id, conversationId is null ? page : $"{page}/{conversationId}") { Question = question, Step = "Chat_Checking" };
        return Start(request, isAi: true, async cancellationToken =>
        {
            var asked = new ChatRequest(record, conversationId, question, settings.Ai!, settings.AllowsInternet && readsWikipedia, Texts.Get("Chat_Refusal"), searchesWeb);
            var answer = await ChatsOf(account).AskAsync(asked, progress =>
            {
                request.Step = LookupLabels.KeyOf(progress.Step);
                request.Answer = progress.Text;
            }, cancellationToken);
            request.IsAnswered = true;
            request.Message = LookupLabels.Describe(answer.Search);
            request.Next = $"{page}/{answer.ConversationId}{(request.Message is null ? string.Empty : $"?{AiRequest.Key}={request.Id}")}#fin";
        });
    }

    /// <summary>Arrête tout, avec le serveur.</summary>
    public async Task CloseAsync()
    {
        foreach (var request in _requests.Values)
        {
            await request.Stop.CancelAsync();
        }

        await Task.WhenAll(_requests.Values.Select(request => request.Work));
        _requests.Clear();
        temporary.Clear();
    }

    private AiRequest Start(AiRequest request, bool isAi, Func<CancellationToken, Task> work)
    {
        Forget(request.AccountId);
        _requests[request.Id] = request;
        request.Stop.CancelAfter(MaxDuration);

        // Task.Run garde la langue de la personne, qui sert aux messages et à la réponse de l'IA.
        request.Work = Task.Run(() => RunAsync(request, isAi, work), CancellationToken.None);
        return request;
    }

    private async Task RunAsync(AiRequest request, bool isAi, Func<CancellationToken, Task> work)
    {
        try
        {
            await work(request.Stop.Token);
        }
        catch (OperationCanceledException) when (request.Stop.IsCancellationRequested)
        {
            request.GoBack(null);
        }
#pragma warning disable CA1031 // Une IA arrêtée ou une base occupée ne doit pas arrêter le serveur.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailure(logger, exception);
            request.GoBack(exception is LookupException problem ? LookupLabels.Describe(problem.Problem, isAi) : Texts.Get("Web_RequestFailed"));
        }
        finally
        {
            request.EndedAt = clock.GetUtcNow().UtcDateTime;
        }
    }

    private void Forget(Guid accountId)
    {
        var limit = clock.GetUtcNow().UtcDateTime - Kept;
        foreach (var old in _requests.Values.Where(request => request.EndedAt < limit))
        {
            _requests.TryRemove(old.Id, out _);
        }

        var mine = _requests.Values.Where(request => request.AccountId == accountId).ToList();
        foreach (var ended in mine.Where(request => request.EndedAt is not null).OrderByDescending(request => request.EndedAt).Skip(MaxKept - 1))
        {
            _requests.TryRemove(ended.Id, out _);
        }

        foreach (var running in mine.Where(request => request.EndedAt is null).OrderByDescending(request => request.StartedAt).Skip(MaxRunning - 1))
        {
            running.Stop.Cancel();
        }
    }

    [LoggerMessage(LogLevel.Warning, "Échec d'une demande faite dans le navigateur")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
