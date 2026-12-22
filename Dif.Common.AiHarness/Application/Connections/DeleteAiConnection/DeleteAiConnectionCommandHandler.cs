using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.DeleteAiConnection;

public sealed class DeleteAiConnectionCommandHandler(
    IAiHostContext host,
    IAiConnectionStore connections) : ICommandHandler<DeleteAiConnectionCommand>
{
    public async Task<Result> HandleAsync(DeleteAiConnectionCommand command, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(userId, command.Provider, cancellationToken);
        if (connection is null)
        {
            return Result.Fail(AiConnectionFailures.ConnectionNotFound(command.Provider));
        }

        connections.Remove(connection);
        return Result.Ok();
    }
}
