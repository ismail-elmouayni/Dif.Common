using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Local;
using Dif.Common.AiHarness.Mcp;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// Maps every route of the harness: providers and models, connections, the tenant routes (policy, status, action log, conversations, turns, actions,
/// local status, tenant MCP connections), the caller's MCP connections, the external MCP protocol (only when <c>Ai:Mcp:Enabled</c>) and the local
/// engine's health (only when <c>Ai:Local:Enabled</c>, outside <c>/health</c>). Route templates come from <see cref="AiRouteOptions"/>.
/// </summary>
public static class AiHarnessEndpoints
{
    /// <summary>The platform route of the local engine's health. Never part of the host's own readiness.</summary>
    public const string LocalHealthPath = "/health/ai-local";

    public static IEndpointRouteBuilder MapAiHarness(this IEndpointRouteBuilder app)
    {
        var routes = app.ServiceProvider.GetRequiredService<AiRouteOptions>();
        app.MapAiConnectionEndpoints();
        app.MapAiMcpConnectionEndpoints();
        app.MapAiTenantEndpoints(routes);
        app.MapAiMcp();
        MapLocalHealth(app, routes);
        return app;
    }

    private static void MapLocalHealth(IEndpointRouteBuilder app, AiRouteOptions routes)
    {
        if (!app.ServiceProvider.GetRequiredService<LocalAiModelOptions>().Enabled)
        {
            return;
        }

        var health = app.MapHealthChecks(LocalHealthPath, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(LocalAiHealthCheck.Tag),
        });
        routes.ConfigureLocalHealthEndpoint?.Invoke(health);
        health.WithName("LocalAiHealth");
    }
}
