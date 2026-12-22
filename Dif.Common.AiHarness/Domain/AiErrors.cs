using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Domain;

/// <summary>Domain errors of the AI harness. Validation errors name their property; state conflicts are conflict errors.</summary>
internal static class AiErrors
{
    internal static ValidationError AllowedNotPermitted(string level) =>
        new($"The decision 'Allowed' is not permitted at level {level}: a human confirmation is required.", "Decision");

    internal static ValidationError LevelNotAvailable(string level) =>
        new($"The action level {level} is not available.", "Level");

    internal static ValidationError MessageEmpty() =>
        new("The message cannot be empty.", "Text");

    internal static ValidationError MessageTooLong(int maxLength) =>
        new($"The message cannot exceed {maxLength} characters.", "Text");

    internal static ValidationError InvalidKey() =>
        new("The API key is empty or too short.", "ApiKey");

    internal static ValidationError InvalidModel() =>
        new("The model is required.", "ModelId");

    internal static ValidationError InvalidBudget() =>
        new("The monthly token budget must be greater than zero.", "MonthlyTokenBudget");

    internal static ValidationError InvalidMonth() =>
        new("The month must use the yyyy-MM format.", "Month");

    internal static ValidationError NegativeTokens() =>
        new("The number of tokens cannot be negative.", "Tokens");

    internal static ValidationError ConsentRequired() =>
        new("The consent to send data to the provider is required.", "AcceptDataSharing");

    internal static ValidationError NotVerified() =>
        new("The connection must be tested and the model confirmed compatible with tool calls before activation.", "Status");

    internal static ValidationError VerificationResultInvalid() =>
        new("A test result can state tool-call compatibility only when the connection is established.", "Status");

    internal static ConflictError IllegalTransition(string from, string to) =>
        new($"Illegal transition from {from} to {to}.", "Status");

    internal static ConflictError Expired() =>
        new("The confirmation has expired.", "ExpiresAt");

    internal static ValidationError McpScopeInvalid(string scope) =>
        new($"The scope '{scope}' is not a scope of an external AI client (mcp:read or mcp:write).", "Scopes");

    internal static ValidationError McpReadScopeRequired() =>
        new("The mcp:read scope is required to connect an external AI client.", "Scopes");

    internal static ValidationError LocalModelRefFormat() =>
        new("The local model reference must use the form identifier@revision/quantization.", "ModelRef");

    internal static ValidationError LocalModelRefPart(string part) =>
        new($"The part '{part}' of the local model reference is empty or contains a forbidden character.", "ModelRef");

    internal static ValidationError LocalModelRefTooLong(int maxLength) =>
        new($"The local model reference cannot exceed {maxLength} characters.", "ModelRef");
}
