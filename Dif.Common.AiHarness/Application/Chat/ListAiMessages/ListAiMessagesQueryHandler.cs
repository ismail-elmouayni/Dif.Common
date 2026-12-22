using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.ListAiMessages;

public sealed class ListAiMessagesQueryHandler(IAiHostContext host, IAiConversationStore conversations)
    : IQueryHandler<ListAiMessagesQuery, AiPagedResponse<AiMessageResponse>>
{
    private const int _maxPageSize = 100;

    public async Task<Result<AiPagedResponse<AiMessageResponse>>> HandleAsync(ListAiMessagesQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiPagedResponse<AiMessageResponse>>(AiChatFailures.TenantNotFound(query.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var owned = await conversations.FindAsync(query.ConversationId, userId, query.TenantId, cancellationToken);
        if (owned is null)
        {
            return Result.Fail<AiPagedResponse<AiMessageResponse>>(AiChatFailures.ConversationNotFound(query.ConversationId));
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var (items, total) = await conversations.ListMessagesAsync(query.ConversationId, userId, query.TenantId, query.After, page, pageSize, cancellationToken);
        return Result.Ok(new AiPagedResponse<AiMessageResponse>(items.Select(AiChatMapping.ToResponse).ToList(), total, page, pageSize));
    }
}
