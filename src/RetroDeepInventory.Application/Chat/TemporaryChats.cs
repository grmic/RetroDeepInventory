using System.Collections.Concurrent;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Chat;

/// <summary>Conversations des comptes web qui lisent seulement. Chacun ne voit que les siennes, et la base ne change pas.</summary>
public sealed class TemporaryChats(IAiChat ai, IWebLookup web, IWebSearch search, AppSettings settings, IAuditLog audit)
{
    private readonly ConcurrentDictionary<Guid, IChatService> _chats = [];

    public IChatService For(Guid accountId) => _chats.GetOrAdd(accountId, _ => new ChatService(new MemoryConversationStore(), ai, web, search, settings, audit));

    public void Clear() => _chats.Clear();
}

/// <summary>Garde les conversations en mémoire. Les plus anciennes disparaissent quand leur nombre devient trop grand.</summary>
internal sealed class MemoryConversationStore : IConversationStore
{
    public const int MaxConversations = 30;
    public const int MaxMessages = 200;

    // La plus récente est à la fin.
    private readonly List<Conversation> _conversations = [];
    private readonly Lock _lock = new();

    public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<ConversationSummary>>(
                [.. _conversations.Where(row => row.ItemId == itemId).Reverse().Select(row => new ConversationSummary(row.Id, row.Title))]);
        }
    }

    public Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<ConversationMessage>>([.. _conversations.Find(row => row.Id == conversationId)?.Messages ?? []]);
        }
    }

    public Task AppendAsync(Conversation conversation, IReadOnlyList<ConversationMessage> messages, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var kept = _conversations.Find(row => row.Id == conversation.Id) ?? conversation;
            _conversations.Remove(kept);
            _conversations.Add(kept);
            kept.Messages.AddRange(messages);
            kept.Messages.RemoveRange(0, Math.Max(0, kept.Messages.Count - MaxMessages));
            _conversations.RemoveRange(0, Math.Max(0, _conversations.Count - MaxConversations));
        }

        return Task.CompletedTask;
    }

    public Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _conversations.Find(row => row.Id == conversationId)?.Title = title;
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _conversations.RemoveAll(row => row.Id == conversationId);
        }

        return Task.CompletedTask;
    }
}
