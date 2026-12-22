using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.ListAiConnectionModels;

/// <summary>
/// Reads the cache first. When no list was ever read with the stored key, the provider is asked once and the result is kept, so later views do not
/// call the provider again.
/// </summary>
public sealed class ListAiConnectionModelsQueryHandler(
    IAiHostContext host,
    IAiConnectionStore connections,
    AiModelListing listing,
    AiModelCatalog catalog,
    IUnitOfWork unitOfWork) : IQueryHandler<ListAiConnectionModelsQuery, AiConnectionModelsResponse>
{
    public async Task<Result<AiConnectionModelsResponse>> HandleAsync(ListAiConnectionModelsQuery query, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(userId, query.Provider, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<AiConnectionModelsResponse>(AiConnectionFailures.ConnectionNotFound(query.Provider));
        }

        if (connection.ModelsListedAt is null)
        {
            var refreshed = await listing.RefreshAsync(connection, cancellationToken);
            if (refreshed.IsFailed)
            {
                return Result.Fail<AiConnectionModelsResponse>(refreshed.Errors);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Ok(AiConnectionMapping.ToModelsResponse(connection, catalog));
    }
}
