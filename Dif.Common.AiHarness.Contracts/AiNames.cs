namespace Dif.Common.AiHarness.Contracts;

/// <summary>
/// Wire names of the AI harness. The domain enums use the same spelling, so the application maps them with <c>ToString()</c>.
/// Texts shown to people are not part of the contracts: the client resolves them from its resources.
/// </summary>
public static class AiNames
{
    public static class MessageKinds
    {
        public const string User = "user";
        public const string Assistant = "assistant";
        public const string ToolCall = "tool_call";
        public const string ToolResult = "tool_result";
        public const string Confirmation = "confirmation";
        public const string Proposal = "proposal";
        public const string Notice = "notice";
    }

    /// <summary>Readiness of a local assistant as shown to members.</summary>
    public static class LocalStates
    {
        public const string Ready = "Ready";
        public const string Loading = "Loading";
        public const string ModelMissing = "ModelMissing";
        public const string Incompatible = "Incompatible";
        public const string InsufficientResources = "InsufficientResources";
        public const string Busy = "Busy";
        public const string InferenceError = "InferenceError";
    }

    public static class TurnStates
    {
        public const string Completed = "completed";
        public const string LimitReached = "limit_reached";
        public const string Stopped = "stopped";
        public const string ProviderError = "provider_error";
        public const string AwaitingConfirmation = "awaiting_confirmation";
        public const string Disabled = "disabled";

        /// <summary>The platform engine is busy and the turn waited too long in the queue.</summary>
        public const string Busy = "provider_busy";
    }

    /// <summary>Status of one tool result, as the model and the turn diagnostics read it.</summary>
    public static class ToolStatuses
    {
        public const string Completed = "completed";
        public const string Refused = "refused";
        public const string Failed = "failed";
        public const string AwaitingConfirmation = "awaiting_confirmation";
    }

    public static class ActionStatuses
    {
        public const string Proposed = "Proposed";
        public const string AwaitingConfirmation = "AwaitingConfirmation";
        public const string Refused = "Refused";
        public const string Running = "Running";
        public const string Succeeded = "Succeeded";
        public const string Failed = "Failed";
        public const string NeedsVerification = "NeedsVerification";
    }

    public static class Severities
    {
        public const string Info = "info";
        public const string Warning = "warning";
    }

    public static class FindingSources
    {
        public const string Ai = "ai";
        public const string ServerCheck = "server_check";
    }

    public static class CheckStates
    {
        public const string Ok = "ok";
        public const string Finding = "finding";
        public const string Unavailable = "unavailable";
    }

    /// <summary>Tool-calling verdict of one model for a connection (<c>NotTested</c> until a probe ran).</summary>
    public static class Compatibilities
    {
        public const string NotTested = "NotTested";
        public const string Compatible = "Compatible";
        public const string Incompatible = "Incompatible";
    }

    public static class ConnectionStatuses
    {
        public const string NotConfigured = "NotConfigured";
        public const string Connecting = "Connecting";
        public const string Connected = "Connected";
        public const string Revoked = "Revoked";
        public const string ModelUnavailable = "ModelUnavailable";
        public const string ProviderError = "ProviderError";
    }

    /// <summary>State of an external MCP connection as shown to the member, computed from the connection and the tenant policy.</summary>
    public static class McpConnectionStates
    {
        public const string Connected = "Connected";
        public const string Revoked = "Revoked";
        public const string Expired = "Expired";
        public const string AssistantSuspended = "AssistantSuspended";
        public const string AssistantDisabled = "AssistantDisabled";
        public const string McpNotAllowed = "McpNotAllowed";
    }

    /// <summary>OAuth scopes an external MCP client may be granted. There is no administration scope.</summary>
    public static class McpScopes
    {
        public const string Read = "mcp:read";
        public const string Write = "mcp:write";
    }

    /// <summary>How an action or a connection was authorised: the member's own API key, or an external MCP client.</summary>
    public static class AccessModes
    {
        public const string ApiKey = "ApiKey";
        public const string Mcp = "Mcp";
    }
}
