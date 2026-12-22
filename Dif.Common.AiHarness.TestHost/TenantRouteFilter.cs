using Dif.Common.AiHarness.Api;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dif.Common.AiHarness.TestHost;

/// <summary>
/// The tenant endpoint convention of the host: every tenant route establishes the tenant from its route value before the handler runs. The host
/// checks the membership; a caller who is not a member of the tenant gets the same answer as for an unknown tenant.
/// </summary>
public sealed class TenantRouteFilter(IAiHostContext host, AiRouteOptions routes) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var raw = context.HttpContext.Request.RouteValues[routes.TenantParameter]?.ToString();
        if (!Guid.TryParse(raw, out var tenantId) || !await host.EstablishTenantAsync(tenantId, context.HttpContext.RequestAborted))
        {
            return Results.NotFound();
        }

        return await next(context);
    }
}
