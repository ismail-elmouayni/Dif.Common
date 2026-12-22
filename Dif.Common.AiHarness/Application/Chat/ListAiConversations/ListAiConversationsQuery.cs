using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Chat.ListAiConversations;

/// <summary>One page of the caller's conversations in the tenant, newest first.</summary>
public sealed record ListAiConversationsQuery(Guid TenantId, int Page = 1, int PageSize = 20)
    : IQuery<AiPagedResponse<AiConversationResponse>>;
