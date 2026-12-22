using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.ResultExtensions.Errors;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions;

/// <summary>Errors of the action use cases. A missing action is reported as not found for every caller.</summary>
public static class AiActionAccess
{
    public static NotFoundError ActionNotFound(Guid actionId) =>
        new(AiServerTexts.Get("Failure.ActionNotFound"), "AiAction", actionId.ToString());

    public static NotFoundError TenantNotFound(Guid tenantId) =>
        new(AiServerTexts.Get("Failure.TenantNotFound"), "Tenant", tenantId.ToString());

    public static ConflictError Conflict(string message) => new(message, resourceId: null);

    /// <summary>The error type of a temporary failure: the caller may retry, and nothing it asked for has happened.</summary>
    public const string UnavailableErrorType = "AiUnavailable";

    /// <summary>A temporary failure (for example inputs that could not be re-read): the action stays as it was and the decision can be sent again.</summary>
    public static Error Unavailable(string message) => new Error(message).WithMetadata("ErrorType", UnavailableErrorType);

    public static ValidationError Invalid(string message, string propertyName) => new(message, propertyName);
}
