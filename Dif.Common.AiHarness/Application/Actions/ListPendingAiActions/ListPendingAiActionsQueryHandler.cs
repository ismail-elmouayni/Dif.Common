using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions.ListPendingAiActions;

/// <summary>
/// The pending confirmations of the caller. An impersonation or a caller without write right gets a zero count, never an error and never the existence
/// of other actions.
/// </summary>
public sealed class ListPendingAiActionsQueryHandler(IAiHostContext host, IAiActionStore actions, TimeProvider clock)
    : IQueryHandler<ListPendingAiActionsQuery, PendingAiActionsResponse>
{
    /// <summary>Longest list returned; the count is still exact above it.</summary>
    public const int MaxItems = 200;

    public async Task<Result<PendingAiActionsResponse>> HandleAsync(ListPendingAiActionsQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<PendingAiActionsResponse>(AiActionAccess.TenantNotFound(query.TenantId));
        }

        var rights = await host.GetRightsAsync(cancellationToken);
        if (rights.IsImpersonating || !rights.CanWrite)
        {
            return Result.Ok(new PendingAiActionsResponse(0, []));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var (count, items) = await actions.ListPendingAsync(query.TenantId, userId, clock.GetUtcNow(), MaxItems, cancellationToken);
        var ordered = items
            .OrderBy(action => action.CreatedAt)
            .ThenBy(action => action.Id)
            .Select(AiActionMapping.ToPending)
            .ToList();
        return Result.Ok(new PendingAiActionsResponse(count, ordered));
    }
}
