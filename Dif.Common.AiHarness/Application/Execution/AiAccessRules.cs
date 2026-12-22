using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>The member's own right on the tenant, as a decision: an impersonated session or a missing right is forbidden.</summary>
public static class AiAccessRules
{
    public static AiPolicyDecision DecisionFor(AiMemberRights rights, bool requiresWrite)
    {
        if (rights.IsImpersonating)
        {
            return AiPolicyDecision.Forbidden;
        }

        var allowed = requiresWrite ? rights.CanWrite : rights.CanRead;
        return allowed ? AiPolicyDecision.Allowed : AiPolicyDecision.Forbidden;
    }
}

/// <summary>The stable reason codes of the executor. Their values are the wire codes kept by the public contract.</summary>
public static class AiRefusalReasons
{
    public const string TenantNotEstablished = McpRefusalCodes.TenantNotEstablished;
    public const string Impersonation = "impersonation";
    public const string ToolUnavailable = McpRefusalCodes.ToolUnavailable;
    public const string ConversationNotFound = "conversation_not_found";
    public const string ConversationExpired = "conversation_expired";
    public const string ConnectionInactive = "connection_inactive";
    public const string ConnectionNotFound = "connection_not_found";
    public const string ConnectionRevoked = McpRefusalCodes.ConnectionRevoked;
    public const string ConnectionExpired = "connection_expired";
    public const string TenantAccessLost = McpRefusalCodes.TenantAccessLost;
    public const string TenantMismatch = "company_mismatch";
    public const string AiDisabled = "ai_disabled";
    public const string AiSuspended = "ai_suspended";
    public const string ProviderNotAllowed = "provider_not_allowed";
    public const string ExternalAccessClosed = "mcp_not_allowed";
    public const string ScopeMissing = "scope_missing";
    public const string ForbiddenByPolicy = "forbidden_by_policy";
    public const string InsufficientRight = "insufficient_right";
    public const string UnknownCapability = McpRefusalCodes.UnknownCapability;
    public const string ToolCallLimit = "tool_call_limit";
    public const string ArgumentsTooLarge = "arguments_too_large";
    public const string InvalidArguments = McpRefusalCodes.InvalidArguments;
    public const string BudgetExceeded = "budget_exceeded";
    public const string TargetNotFound = "target_not_found";
    public const string InvalidState = "invalid_state";
    public const string Forbidden = "forbidden";
}
