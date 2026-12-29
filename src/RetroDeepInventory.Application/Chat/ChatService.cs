using System.Text;
using RetroDeepInventory.Application.Ai;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Chat;

internal sealed class ChatService(IConversationStore store, IAiChat ai, IWebLookup web, IWebSearch search, AppSettings settings, IAuditLog audit) : IChatService
{
    private const int TitleLength = 60;
    private const int MaxPages = 3;
    private const string ThinkingStart = "<think>";
    private const string ThinkingEnd = "</think>";

    // Le même article sert à toute la conversation : Wikipédia n'est interrogée qu'une fois.
    private (FactKey Key, WebPage? Page, string? Text)? _article;

    private sealed record FactKey(HardwareKind Kind, string Name, string? Manufacturer);

    public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken) =>
        store.ListAsync(itemId, cancellationToken);

    public Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken) =>
        store.ReadAsync(conversationId, cancellationToken);

    public async Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken)
    {
        await store.RenameAsync(conversationId, TitleFrom(title, Conversation.MaxTitleLength), cancellationToken);
        audit.Write(AuditAction.ConversationRenamed);
    }

    public async Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        await store.DeleteAsync(conversationId, cancellationToken);
        audit.Write(AuditAction.ConversationDeleted);
    }

    public async Task<ChatAnswer> AskAsync(ChatRequest request, Action<ChatProgress> report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(report);
        var itemId = request.Record.Id ?? throw new ArgumentException("La fiche n'est pas enregistrée.", nameof(request));
        var question = request.Question.Trim();
        ArgumentException.ThrowIfNullOrEmpty(question);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(question.Length, ChatRequest.MaxQuestionLength);
        var asked = new ConversationMessage { Role = ChatRole.User, Text = question };
        var history = request.ConversationId is { } known ? await store.ReadAsync(known, cancellationToken) : [];
        var conversation = new Conversation
        {
            Id = request.ConversationId ?? Guid.CreateVersion7(),
            ItemId = itemId,
            Title = TitleFrom(question, TitleLength),
        };

        async Task<ChatAnswer> KeepAsync(string text, string? model, IReadOnlyList<Uri> sources, LookupProblem? problem)
        {
            var answer = new ConversationMessage
            {
                Role = ChatRole.Assistant,
                Text = text,
                Model = model,
                Source = sources.Count == 0 ? null : string.Join('\n', sources.Select(source => source.AbsoluteUri)),
            };

            // Une réponse déjà lue par l'utilisateur est gardée, même s'il vient d'arrêter la suite.
            await store.AppendAsync(conversation, [asked, answer], CancellationToken.None);
            audit.Write(AuditAction.QuestionAsked, request.Record.Name);
            return new ChatAnswer(conversation.Id, answer, problem);
        }

        report(new ChatProgress(ChatStep.CheckingTopic, string.Empty));
        var topic = await ai.ChooseAsync(
            request.Server, ChatPrompts.Topic(settings.PromptOf(AiPrompt.Topic), request.Record, history, question), ChatPrompts.Topics, cancellationToken);
        if (ChatPrompts.IsOffTopic(topic))
        {
            return await KeepAsync(request.Refusal, null, [], null);
        }

        var (page, article) = (default(WebPage), default(string));
        if (request.ReadsWikipedia)
        {
            report(new ChatProgress(ChatStep.ReadingArticle, string.Empty));
            (page, article) = await FindArticleAsync(request, cancellationToken);
            article = article is null ? null : await SelectAsync(request, history, article, question, cancellationToken);
        }

        var sources = page is null || article is null ? new List<Uri>() : [page.Address];
        var (pages, problem) = (default(string), default(LookupProblem?));
        if (request.SearchesWeb && settings.CanSearchWeb)
        {
            try
            {
                var length = ChatPrompts.ArticleLengthFor(request.Server);
                var (found, words) = await SearchAsync(request, history, article, question, report, cancellationToken);
                if (found.Count > 0)
                {
                    // Les pages répondent à la question mieux que l'article, qui garde un tiers de la place.
                    article = article is null ? null : Passages.Select(article, [words, question], length / 3);
                    pages = ChatPrompts.Join(found, words, question, article is null ? length : length * 2 / 3);
                    sources.AddRange(found.Select(entry => entry.Address));
                }
            }
            catch (LookupException exception)
            {
                // L'IA répond sans ces pages, et l'écran dit pourquoi.
                problem = exception.Problem;
            }
        }

        report(new ChatProgress(ChatStep.Answering, string.Empty));
        var received = new StringBuilder();
        var visible = string.Empty;
        try
        {
            await foreach (var part in ai.AnswerAsync(
                request.Server, ChatPrompts.Answer(settings.PromptOf(AiPrompt.Answer), request.Record, history, article, pages, question), cancellationToken))
            {
                received.Append(part);
                visible = WithoutThinking(received.ToString());
                report(new ChatProgress(ChatStep.Answering, visible));
                if (received.Length > ConversationMessage.MaxTextLength / 2)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (visible.Length > 0
            && (exception is LookupException || cancellationToken.IsCancellationRequested))
        {
            return await KeepAsync($"{visible} […]", request.Server.Model, sources, problem);
        }

        return visible.Length > 0
            ? await KeepAsync(visible, request.Server.Model, sources, problem)
            : throw new LookupException(LookupProblem.UnexpectedAnswer);
    }

    /// <summary>Sans article, l'IA répond de mémoire : une panne de Wikipédia n'arrête pas la conversation.</summary>
    private async Task<(WebPage? Page, string? Text)> FindArticleAsync(ChatRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Record.Name))
        {
            return (null, null);
        }

        var key = new FactKey(request.Record.Kind, request.Record.Name, request.Record.Manufacturer);
        if (_article is { } cached && cached.Key == key)
        {
            return (cached.Page, cached.Text);
        }

        try
        {
            var page = await web.SearchAsync(new FactQuery(key.Kind, key.Name, key.Manufacturer), cancellationToken) is [{ IsLikely: true } first, ..]
                ? first
                : null;
            var text = page is null ? null : await web.ReadTextAsync(page, cancellationToken);
            _article = (key, page, text);
            return (page, text);
        }
        catch (LookupException)
        {
            return (null, null);
        }
    }

    /// <summary>Demande au modèle s'il sait déjà répondre. Sinon, seuls le nom de l'objet et des mots de la question partent.</summary>
    private async Task<(IReadOnlyList<FoundPage> Pages, string Words)> SearchAsync(
        ChatRequest request,
        IReadOnlyList<ConversationMessage> history,
        string? article,
        string question,
        Action<ChatProgress> report,
        CancellationToken cancellationToken)
    {
        report(new ChatProgress(ChatStep.CheckingArticle, string.Empty));
        var found = await ai.ExtractAsync(
            request.Server,
            ChatPrompts.Web(settings.PromptOf(AiPrompt.Web), request.Record, history, article, question),
            ChatPrompts.WebFields,
            cancellationToken);
        if (ChatPrompts.SearchFrom(found, request.Record, question) is not { } words)
        {
            return ([], string.Empty);
        }

        report(new ChatProgress(ChatStep.SearchingWeb, string.Empty));
        var pages = await search.SearchAsync(settings.WebSearchKey!, words, cancellationToken);
        return ([.. pages.Where(page => !page.Address.Host.EndsWith(".wikipedia.org", StringComparison.Ordinal) || article is null).Take(MaxPages)], words);
    }

    private async Task<string> SelectAsync(
        ChatRequest request, IReadOnlyList<ConversationMessage> history, string article, string question, CancellationToken cancellationToken)
    {
        var length = ChatPrompts.ArticleLengthFor(request.Server);
        if (article.Length <= length)
        {
            return article;
        }

        var found = await ai.ExtractAsync(
            request.Server,
            ChatPrompts.Keywords(settings.PromptOf(AiPrompt.Keywords), request.Record, history, question),
            ChatPrompts.KeywordFields,
            cancellationToken);
        return Passages.Select(article, [ChatPrompts.KeywordsIn(found), question], length);
    }

    /// <summary>Certains modèles écrivent leur réflexion avant leur réponse.</summary>
    internal static string WithoutThinking(string text)
    {
        var trimmed = text.TrimStart();
        if (trimmed.StartsWith(ThinkingStart, StringComparison.Ordinal))
        {
            var end = trimmed.IndexOf(ThinkingEnd, StringComparison.Ordinal);
            return end < 0 ? string.Empty : trimmed[(end + ThinkingEnd.Length)..].Trim();
        }

        // Le début de la balise peut arriver avant sa fin.
        return ThinkingStart.StartsWith(trimmed, StringComparison.Ordinal) ? string.Empty : trimmed.TrimEnd();
    }

    private static string TitleFrom(string text, int length) =>
        ChatPrompts.Shorten(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), length);
}
