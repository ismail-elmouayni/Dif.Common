using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.ListAiConnections;

public sealed class ListAiConnectionsQueryHandler(
    IAiHostContext host,
    IAiConnectionStore connections,
    TimeProvider clock) : IQueryHandler<ListAiConnectionsQuery, IReadOnlyList<AiConnectionResponse>>
{
    public async Task<Result<IReadOnlyList<AiConnectionResponse>>> HandleAsync(ListAiConnectionsQuery query, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var userConnections = await connections.ListAsync(userId, cancellationToken);
        var usage = await connections.FindUsageAsync(userId, AiTokenUsage.MonthOf(clock.GetUtcNow()), cancellationToken);
        var tokens = usage?.Tokens ?? 0;
        IReadOnlyList<AiConnectionResponse> responses = userConnections
            .Select(connection => AiConnectionMapping.ToResponse(connection, tokens))
            .ToList();
        return Result.Ok(responses);
    }
}
