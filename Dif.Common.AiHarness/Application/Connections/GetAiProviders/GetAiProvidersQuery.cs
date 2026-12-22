using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Connections.GetAiProviders;

/// <summary>The onboarding of the providers: where to create a key and the billing notice.</summary>
public sealed record GetAiProvidersQuery : IQuery<IReadOnlyList<AiProviderOnboardingResponse>>;
