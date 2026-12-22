using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.ListAiModels;

/// <summary>
/// Models of the catalog whose provider the host registered. A model of an undeclared provider is not offered, so that no authentication mode is
/// guessed for it.
/// </summary>
public sealed class ListAiModelsQueryHandler(AiModelCatalog catalog, AiProviderCatalog providers)
    : IQueryHandler<ListAiModelsQuery, IReadOnlyList<AiModelResponse>>
{
    public Task<Result<IReadOnlyList<AiModelResponse>>> HandleAsync(ListAiModelsQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<AiModelResponse> models = catalog.List()
            .Where(model => providers.TryGet(model.Provider, out _))
            .Select(model => AiConnectionMapping.ToResponse(model, providers.AuthModeOf(model.Provider)))
            .ToList();
        return Task.FromResult(Result.Ok(models));
    }
}
