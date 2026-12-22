using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Microsoft.AspNetCore.Http;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// The membership rule of every tenant route, enforced by the package: the tenant of the route must be established for the caller through
/// <see cref="IAiHostContext.EstablishTenantAsync"/>. A caller who is not an active member of the tenant is refused with 403 (the forbidden answer of the
/// harness), before the handler runs.
/// <para>
/// The filter is added after the host's <see cref="AiRouteOptions.ConfigureTenantEndpoints"/>, so a host that already established the tenant in its own
/// filter (the same request, the same tenant) is not asked again: no second membership query and no state reset.
/// </para>
/// </summary>
internal sealed class AiTenantMembershipFilter(IAiHostContext host, AiRouteOptions routes) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var raw = context.HttpContext.Request.RouteValues[routes.TenantParameter]?.ToString();
        if (!Guid.TryParse(raw, out var tenantId))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (host.TenantId == tenantId)
        {
            return await next(context);
        }

        if (!await host.EstablishTenantAsync(tenantId, context.HttpContext.RequestAborted))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
