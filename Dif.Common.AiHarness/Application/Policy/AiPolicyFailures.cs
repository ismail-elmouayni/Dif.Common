using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Application.Policy;

/// <summary>Errors of the policy use cases.</summary>
public static class AiPolicyFailures
{
    public static NotFoundError TenantNotFound(Guid tenantId) =>
        new(AiServerTexts.Get("Failure.TenantNotFound"), "Tenant", tenantId.ToString());

    public static ConflictError Conflict(string message) => new(message, resourceId: null);

    public static ValidationError Invalid(string message, string propertyName) => new(message, propertyName);
}
