using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class SqliteConversationStore(IDbContextFactory<InventoryDbContext> contexts) : IConversationStore
{
    public async Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Set<Conversation>().AsNoTracking()
            .Where(conversation => conversation.ItemId == itemId)
            .OrderByDescending(conversation => conversation.Messages.Max(message => (DateTime?)message.SentAt))
            .Select(conversation => new ConversationSummary(conversation.Id, conversation.Title))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConversationMessage>> ReadAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        return await context.Set<ConversationMessage>().AsNoTracking()
            .Where(message => message.ConversationId == conversationId)
            .OrderBy(message => message.Order)
            .ToListAsync(cancellationToken);
    }

    public async Task AppendAsync(
        Conversation conversation, IReadOnlyList<ConversationMessage> messages, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await context.Set<Conversation>().AnyAsync(row => row.Id == conversation.Id, cancellationToken))
        {
            context.Entry(conversation).State = EntityState.Added;
        }

        var order = await context.Set<ConversationMessage>().Where(row => row.ConversationId == conversation.Id)
            .MaxAsync(row => (int?)row.Order, cancellationToken) ?? 0;
        foreach (var message in messages)
        {
            message.ConversationId = conversation.Id;
            message.Order = ++order;
            context.Entry(message).State = EntityState.Added;
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RenameAsync(Guid conversationId, string title, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await context.Set<Conversation>().Where(row => row.Id == conversationId)
            .ExecuteUpdateAsync(row => row.SetProperty(value => value.Title, title), cancellationToken);
    }

    public async Task DeleteAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        await using var context = await contexts.CreateDbContextAsync(cancellationToken);
        await context.Set<Conversation>().Where(row => row.Id == conversationId).ExecuteDeleteAsync(cancellationToken);
    }
}
