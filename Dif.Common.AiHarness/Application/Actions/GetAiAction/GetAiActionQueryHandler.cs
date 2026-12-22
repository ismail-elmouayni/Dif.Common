using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions.GetAiAction;

public sealed class GetAiActionQueryHandler(IAiHostContext host, IAiActionStore actions) : IQueryHandler<GetAiActionQuery, AiActionResponse>
{
    public async Task<Result<AiActionResponse>> HandleAsync(GetAiActionQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.TenantNotFound(query.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var action = await actions.FindAsync(query.ActionId, userId, query.TenantId, cancellationToken);
        return action is null
            ? Result.Fail<AiActionResponse>(AiActionAccess.ActionNotFound(query.ActionId))
            : Result.Ok(AiActionMapping.ToResponse(action));
    }
}
