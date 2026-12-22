using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Application.Actions;

/// <summary>Errors of the action use cases. A missing action is reported as not found for every caller.</summary>
public static class AiActionAccess
{
    public static NotFoundError ActionNotFound(Guid actionId) =>
        new(AiServerTexts.Get("Failure.ActionNotFound"), "AiAction", actionId.ToString());

    public static NotFoundError TenantNotFound(Guid tenantId) =>
        new(AiServerTexts.Get("Failure.TenantNotFound"), "Tenant", tenantId.ToString());

    public static ConflictError Conflict(string message) => new(message, resourceId: null);

    public static ValidationError Invalid(string message, string propertyName) => new(message, propertyName);
}
