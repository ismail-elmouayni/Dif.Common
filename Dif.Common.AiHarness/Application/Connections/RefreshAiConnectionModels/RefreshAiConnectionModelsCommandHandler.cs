using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.RefreshAiConnectionModels;

public sealed class RefreshAiConnectionModelsCommandHandler(
    IAiHostContext host,
    IAiConnectionStore connections,
    AiModelListing listing,
    AiModelCatalog catalog) : ICommandHandler<RefreshAiConnectionModelsCommand, AiConnectionModelsResponse>
{
    public async Task<Result<AiConnectionModelsResponse>> HandleAsync(RefreshAiConnectionModelsCommand command, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(userId, command.Provider, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<AiConnectionModelsResponse>(AiConnectionFailures.ConnectionNotFound(command.Provider));
        }

        var refreshed = await listing.RefreshAsync(connection, cancellationToken);
        if (refreshed.IsFailed)
        {
            return Result.Fail<AiConnectionModelsResponse>(refreshed.Errors);
        }

        return Result.Ok(AiConnectionMapping.ToModelsResponse(connection, catalog));
    }
}
