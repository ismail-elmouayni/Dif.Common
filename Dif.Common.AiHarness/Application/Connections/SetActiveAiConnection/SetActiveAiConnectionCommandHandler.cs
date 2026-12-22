using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.SetActiveAiConnection;

public sealed class SetActiveAiConnectionCommandHandler(
    IAiHostContext host,
    IAiConnectionStore connections,
    TimeProvider clock) : ICommandHandler<SetActiveAiConnectionCommand, AiConnectionResponse>
{
    public async Task<Result<AiConnectionResponse>> HandleAsync(SetActiveAiConnectionCommand command, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(userId, command.Provider, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<AiConnectionResponse>(AiConnectionFailures.ConnectionNotFound(command.Provider));
        }

        var activated = connection.Activate();
        if (activated.IsFailed)
        {
            return Result.Fail<AiConnectionResponse>(activated.Errors);
        }

        var others = await connections.ListAsync(userId, cancellationToken);
        foreach (var other in others.Where(other => !other.Provider.Equals(command.Provider) && other.IsActive))
        {
            other.Deactivate();
        }

        var usage = await connections.FindUsageAsync(userId, AiTokenUsage.MonthOf(clock.GetUtcNow()), cancellationToken);
        return Result.Ok(AiConnectionMapping.ToResponse(connection, usage?.Tokens ?? 0));
    }
}
