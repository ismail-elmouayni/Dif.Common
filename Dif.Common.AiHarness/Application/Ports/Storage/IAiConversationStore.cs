using Dif.Common.AiHarness.Domain.Conversations;

namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// Conversations and their messages. Every read takes the user and the tenant explicitly: a conversation of another user or another tenant is
/// reported as not found.
/// </summary>
public interface IAiConversationStore
{
    /// <summary>Loads the conversation with its messages when it belongs to the user and the tenant.</summary>
    Task<AiConversation?> FindAsync(Guid conversationId, Guid userId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>The stop instant as stored, read without tracking so that a stop from another instance is seen between the steps of a turn.</summary>
    Task<DateTimeOffset?> FindStopRequestedAtAsync(Guid conversationId, Guid userId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>One page of the user's conversations in the tenant, newest first.</summary>
    Task<(IReadOnlyList<AiConversation> Items, int TotalCount)> ListAsync(
        Guid userId,
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>One page of messages in creation order. <paramref name="after"/> keeps only the messages created later than that instant.</summary>
    Task<(IReadOnlyList<AiMessage> Items, int TotalCount)> ListMessagesAsync(
        Guid conversationId,
        Guid userId,
        Guid tenantId,
        DateTimeOffset? after,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    void Add(AiConversation conversation);

    void Remove(AiConversation conversation);

    /// <summary>Deletes the conversations whose retention ended before <paramref name="now"/>, with their messages, and saves them. Returns their number.</summary>
    Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
