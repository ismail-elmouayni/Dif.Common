using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Conversations;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>In-memory <see cref="IAiConversationStore"/>. Every read is filtered by user and tenant, as the port requires.</summary>
public sealed class InMemoryAiConversationStore : IAiConversationStore
{
    private readonly List<AiConversation> _conversations = [];

    public IReadOnlyList<AiConversation> Conversations => _conversations;

    public Task<AiConversation?> FindAsync(Guid conversationId, Guid userId, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_conversations.FirstOrDefault(item => item.Id == conversationId && item.IsOwnedBy(userId, tenantId)));

    public Task<DateTimeOffset?> FindStopRequestedAtAsync(Guid conversationId, Guid userId, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_conversations.FirstOrDefault(item => item.Id == conversationId && item.IsOwnedBy(userId, tenantId))?.StopRequestedAt);

    public Task<(IReadOnlyList<AiConversation> Items, int TotalCount)> ListAsync(Guid userId, Guid tenantId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var owned = _conversations.Where(item => item.IsOwnedBy(userId, tenantId)).OrderByDescending(item => item.CreatedAt).ToList();
        var items = owned.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(IReadOnlyList<AiConversation>, int)>((items, owned.Count));
    }

    public Task<(IReadOnlyList<AiMessage> Items, int TotalCount)> ListMessagesAsync(
        Guid conversationId,
        Guid userId,
        Guid tenantId,
        DateTimeOffset? after,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var conversation = _conversations.FirstOrDefault(item => item.Id == conversationId && item.IsOwnedBy(userId, tenantId));
        var messages = (conversation?.Messages ?? [])
            .Where(message => after is null || message.CreatedAt > after)
            .ToList();
        var items = messages.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(IReadOnlyList<AiMessage>, int)>((items, messages.Count));
    }

    public void Add(AiConversation conversation) => _conversations.Add(conversation);

    public void Remove(AiConversation conversation) => _conversations.Remove(conversation);

    public Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var expired = _conversations.Where(conversation => conversation.IsExpired(now)).ToList();
        foreach (var conversation in expired)
        {
            _conversations.Remove(conversation);
        }

        return Task.FromResult(expired.Count);
    }
}
