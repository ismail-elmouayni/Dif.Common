using Dif.Common.AiHarness.Application.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// The external MCP server's own health, tagged apart from the host's readiness, so a fault here never makes the host unhealthy. When disabled, the
/// check is healthy and says so: no route, nothing to probe.
/// </summary>
public sealed class McpHealthCheck(AiMcpOptions options) : IHealthCheck
{
    public const string Name = "ai-mcp";

    public const string Tag = "ai-mcp";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!options.Enabled)
        {
            return Task.FromResult(HealthCheckResult.Healthy("External MCP access is disabled."));
        }

        return Task.FromResult(
            Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                ? HealthCheckResult.Healthy("External MCP endpoint is configured.")
                : HealthCheckResult.Unhealthy("The external MCP public base address is not a valid HTTPS URL."));
    }
}
