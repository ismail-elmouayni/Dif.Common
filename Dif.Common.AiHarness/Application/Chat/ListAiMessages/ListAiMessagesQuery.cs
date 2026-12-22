using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Chat.ListAiMessages;

/// <summary>One page of a conversation's messages in creation order. <see cref="After"/> keeps only the messages created later than that instant.</summary>
public sealed record ListAiMessagesQuery(Guid TenantId, Guid ConversationId, DateTimeOffset? After = null, int Page = 1, int PageSize = 50)
    : IQuery<AiPagedResponse<AiMessageResponse>>;
