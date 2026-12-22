using Dif.Common.AiHarness.Application.Ports;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Common;

/// <summary>
/// The tenant administrator check of the administration use cases (action log, policy). The host decides who administers a tenant, through the tenant
/// directory; a caller who does not is refused with a forbidden error.
/// </summary>
public static class AiTenantAccess
{
    public static async Task<bool> IsAdministratorAsync(IAiHostContext host, IAiTenantDirectory tenants, Guid tenantId, CancellationToken cancellationToken)
    {
        var current = await host.GetCurrentUserAsync(cancellationToken);
        if (current is null)
        {
            return false;
        }

        var accessible = await tenants.ListAccessibleTenantsAsync(current.IdentitySubject, cancellationToken);
        return accessible.Any(tenant => tenant.TenantId == tenantId && tenant.CanAdministrate);
    }

    public static Error NotAdministrator(string message) =>
        new Error(message).WithMetadata("ErrorType", "Forbidden");
}
