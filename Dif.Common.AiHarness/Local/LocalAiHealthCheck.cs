using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Contracts;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// The engine's health for platform operators. It is meant for a dedicated endpoint (for example <c>/health/ai-local</c>), never the API's own
/// readiness: an engine outage does not fail the host. Ready is healthy; loading or busy is degraded; anything else is unhealthy. It reads the
/// cached status.
/// </summary>
public sealed class LocalAiHealthCheck(ILocalAiStatusProvider statusProvider) : IHealthCheck
{
    public const string Name = "ai-local";

    public const string Tag = "ai-local";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        var observation = await statusProvider.GetStatusAsync(cancellationToken);
        var data = new Dictionary<string, object> { ["state"] = observation.State, ["provisional"] = observation.Provisional };
        return observation.State switch
        {
            AiNames.LocalStates.Ready => HealthCheckResult.Healthy(observation.Message, data),
            AiNames.LocalStates.Loading or AiNames.LocalStates.Busy => HealthCheckResult.Degraded(observation.Message, data: data),
            _ => HealthCheckResult.Unhealthy(observation.Message, data: data),
        };
    }
}
