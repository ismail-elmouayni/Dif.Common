using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Connections.GetAiProviders;

public sealed class GetAiProvidersQueryHandler(AiProviderOnboardingCatalog onboarding)
    : IQueryHandler<GetAiProvidersQuery, IReadOnlyList<AiProviderOnboardingResponse>>
{
    public Task<Result<IReadOnlyList<AiProviderOnboardingResponse>>> HandleAsync(GetAiProvidersQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<AiProviderOnboardingResponse> providers = onboarding.List().Select(AiConnectionMapping.ToResponse).ToList();
        return Task.FromResult(Result.Ok(providers));
    }
}
