using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.ListAiConversations;

public sealed class ListAiConversationsQueryHandler(IAiHostContext host, IAiConversationStore conversations)
    : IQueryHandler<ListAiConversationsQuery, AiPagedResponse<AiConversationResponse>>
{
    private const int _maxPageSize = 50;

    public async Task<Result<AiPagedResponse<AiConversationResponse>>> HandleAsync(ListAiConversationsQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiPagedResponse<AiConversationResponse>>(AiChatFailures.TenantNotFound(query.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var (items, total) = await conversations.ListAsync(userId, query.TenantId, page, pageSize, cancellationToken);
        return Result.Ok(new AiPagedResponse<AiConversationResponse>(items.Select(AiChatMapping.ToResponse).ToList(), total, page, pageSize));
    }
}
