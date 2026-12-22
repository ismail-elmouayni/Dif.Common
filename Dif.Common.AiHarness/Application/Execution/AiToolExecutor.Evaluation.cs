using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Execution;

public sealed partial class AiToolExecutor
{
    /// <summary>
    /// The gates of a keyed or platform call: impersonation, conversation ownership, connection, tenant policy and the member's own right. The
    /// effective decision is the minimum of the policy and the right.
    /// </summary>
    private async Task<AiAccessVerdict> EvaluateAsync(
        Guid userId,
        Guid tenantId,
        Guid conversationId,
        AiProviderId provider,
        AiCapability capability,
        CancellationToken cancellationToken)
    {
        var rights = await host.GetRightsAsync(cancellationToken);
        if (rights.IsImpersonating)
        {
            return Forbidden(AiRefusalReasons.Impersonation);
        }

        // The information tool exists for the external channel only; the other channels never reach it.
        var authMode = providers.AuthModeOf(provider);
        if (capability.Exposure == AiToolExposure.ExternalMcpOnly && authMode != AiProviderAuthMode.ExternalClient)
        {
            return Forbidden(AiRefusalReasons.ToolUnavailable);
        }

        // An external call is bound to its connection, not to a conversation nor to a personal key.
        if (authMode == AiProviderAuthMode.ExternalClient)
        {
            return await EvaluateExternalAsync(userId, tenantId, conversationId, provider, capability, rights, cancellationToken);
        }

        var conversation = await conversations.FindAsync(conversationId, userId, tenantId, cancellationToken);
        if (conversation is null)
        {
            return Forbidden(AiRefusalReasons.ConversationNotFound);
        }

        if (conversation.IsExpired(clock.GetUtcNow()))
        {
            return Forbidden(AiRefusalReasons.ConversationExpired);
        }

        // A platform-managed provider has no personal connection: the check applies to keyed providers only.
        AiProviderConnection? connection = null;
        if (authMode == AiProviderAuthMode.UserApiKey)
        {
            connection = await connections.FindAsync(userId, provider, cancellationToken);
            if (connection is null || !connection.IsUsable)
            {
                return Forbidden(AiRefusalReasons.ConnectionInactive);
            }
        }

        var policy = await policies.FindAsync(tenantId, cancellationToken) ?? TenantAiPolicy.Create(tenantId);
        if (!policy.Enabled)
        {
            return Forbidden(AiRefusalReasons.AiDisabled);
        }

        if (policy.SuspendedAt is not null)
        {
            return Forbidden(AiRefusalReasons.AiSuspended);
        }

        if (!policy.AllowedProviders.Contains(provider))
        {
            return Forbidden(AiRefusalReasons.ProviderNotAllowed);
        }

        var policyDecision = policy.Evaluate(provider, authMode, capability.Family, capability.Level, ruleSet);
        if (policyDecision == AiPolicyDecision.Forbidden)
        {
            return Forbidden(AiRefusalReasons.ForbiddenByPolicy);
        }

        var userDecision = AiAccessRules.DecisionFor(rights, requiresWrite: capability.Right == AiRequiredRight.Write);
        if (userDecision == AiPolicyDecision.Forbidden)
        {
            return Forbidden(AiRefusalReasons.InsufficientRight);
        }

        return new AiAccessVerdict(AiAccessEvaluator.Effective(policyDecision, userDecision), null, connection);
    }

    /// <summary>
    /// The gates of an external MCP call, in order: the connection, the member's access to the tenant, the tenant's external switch, the assistant, the
    /// connection's scopes, the policy for the family and level, then the member's own right. The first failing gate decides.
    /// </summary>
    private async Task<AiAccessVerdict> EvaluateExternalAsync(
        Guid userId,
        Guid tenantId,
        Guid connectionId,
        AiProviderId provider,
        AiCapability capability,
        AiMemberRights rights,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var connection = mcpConnections is null ? null : await mcpConnections.FindAsync(connectionId, cancellationToken);
        if (connection is null || connection.UserId != userId || connection.TenantId != tenantId)
        {
            return Forbidden(AiRefusalReasons.ConnectionNotFound);
        }

        if (connection.RevokedAt is not null)
        {
            return Forbidden(connection.RevokedReason == AiMcpRevocationReason.MemberRemoved ? AiRefusalReasons.TenantAccessLost : AiRefusalReasons.ConnectionRevoked);
        }

        if (!connection.IsActive(now))
        {
            return Forbidden(AiRefusalReasons.ConnectionExpired);
        }

        if (rights == AiMemberRights.None)
        {
            return Forbidden(AiRefusalReasons.TenantAccessLost);
        }

        var policy = await policies.FindAsync(tenantId, cancellationToken) ?? TenantAiPolicy.Create(tenantId);
        if (!policy.AllowExternalMcpClients)
        {
            return Forbidden(AiRefusalReasons.ExternalAccessClosed);
        }

        if (!policy.Enabled)
        {
            return Forbidden(AiRefusalReasons.AiDisabled);
        }

        if (policy.SuspendedAt is not null)
        {
            return Forbidden(AiRefusalReasons.AiSuspended);
        }

        if (!connection.Allows(capability.Level))
        {
            return Forbidden(AiRefusalReasons.ScopeMissing);
        }

        var authMode = providers.AuthModeOf(provider);
        var policyDecision = capability.Exposure == AiToolExposure.ExternalMcpOnly
            ? AiPolicyDecision.Allowed
            : policy.Evaluate(provider, authMode, capability.Family, capability.Level, ruleSet);
        if (policyDecision == AiPolicyDecision.Forbidden)
        {
            return Forbidden(AiRefusalReasons.ForbiddenByPolicy);
        }

        var userDecision = AiAccessRules.DecisionFor(rights, requiresWrite: capability.Right == AiRequiredRight.Write);
        if (userDecision == AiPolicyDecision.Forbidden)
        {
            return Forbidden(AiRefusalReasons.InsufficientRight);
        }

        return new AiAccessVerdict(AiAccessEvaluator.Effective(policyDecision, userDecision), null, null, connection);
    }

    /// <summary>The pending action of the same call, when a replayed external call finds one: one audit line, no second action, no business effect.</summary>
    private async Task<AiToolResult?> ReplayOfPendingAsync(
        AiToolInvocation invocation,
        Guid tenantId,
        AiCapability capability,
        string canonicalArguments,
        AiPolicyDecision decision,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var pending = await actions.FindPendingByHashAsync(
            invocation.UserId,
            tenantId,
            capability.Name,
            AiContentHash.Sha256Hex(canonicalArguments),
            now,
            cancellationToken);
        if (pending is null)
        {
            return null;
        }

        audit.Record(
            tenantId,
            ReplayAuditAction,
            "AiAction",
            pending.Id.ToString(),
            Json(new
            {
                decision = decision.ToString(),
                status = pending.Status.ToString(),
                reason = "replay_deduplicated",
                replayOf = pending.Id,
                accessMode = AiAccessMode.Mcp.ToString(),
                client = invocation.DeclaredClientName,
            }));
        return new AiToolResult(
            "awaiting_confirmation",
            Json(new { status = "awaiting_confirmation", actionId = pending.Id, message = "A human confirmation is already requested for this action." }),
            pending);
    }

    private async Task<(string Reason, string Message, string? Code)?> CheckLimitsAsync(
        AiToolInvocation invocation,
        AiAccessVerdict verdict,
        JsonObject? schema,
        JsonNode? arguments,
        string canonicalArguments,
        CancellationToken cancellationToken)
    {
        if (invocation.CallsBeforeThisOne >= limits.MaxToolCallsPerTurn)
        {
            return (AiRefusalReasons.ToolCallLimit, $"The limit of {limits.MaxToolCallsPerTurn} tool calls is reached for this turn.", null);
        }

        if (Encoding.UTF8.GetByteCount(canonicalArguments) > limits.MaxArgumentBytes)
        {
            return (AiRefusalReasons.ArgumentsTooLarge, "The tool arguments exceed the allowed size.", null);
        }

        if (schema is not null)
        {
            var missing = AiSchemaValidator.MissingArguments(schema, arguments);
            if (missing.Count > 0)
            {
                return (AiRefusalReasons.InvalidArguments, string.Join(" ", missing.Select(name => $"{name} is required.")), AiToolError.MissingArgumentCode);
            }

            var errors = AiSchemaValidator.Validate(schema, arguments);
            if (errors.Count > 0)
            {
                return (AiRefusalReasons.InvalidArguments, string.Join(" ", errors), null);
            }
        }

        if (verdict.Connection?.MonthlyTokenBudget is { } budget)
        {
            var usage = await connections.FindUsageAsync(invocation.UserId, AiTokenUsage.MonthOf(clock.GetUtcNow()), cancellationToken);
            if (usage is not null && usage.IsOver(budget))
            {
                return (AiRefusalReasons.BudgetExceeded, "The monthly token budget is reached.", null);
            }
        }

        return null;
    }

    private static AiAccessVerdict Forbidden(string reason) => new(AiPolicyDecision.Forbidden, reason, null);

    private static bool IsWrite(AiEffectLevel level) => level is AiEffectLevel.Prepare or AiEffectLevel.Validate or AiEffectLevel.Transmit;

    private static JsonNode? ParseArguments(string argumentsJson)
    {
        try
        {
            return JsonNode.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<AiConfirmationLine> ArgumentLines(JsonNode arguments) =>
        arguments is JsonObject obj
            ? obj.Select(property => new AiConfirmationLine(property.Key, property.Value?.ToJsonString() ?? "null")).ToList()
            : [];

    private static string Summarize(JsonNode? arguments)
    {
        if (arguments is not JsonObject obj)
        {
            return "invalid arguments";
        }

        var text = string.Join(", ", obj.Select(property => $"{property.Key}={property.Value?.ToJsonString()}"));
        return Truncate(text, _summaryMaxLength);
    }

    /// <summary>The model's name for an unregistered capability, sanitized and capped: it is kept in the summary only, never in the audit action.</summary>
    private static string UnknownSummary(string requestedName, JsonNode? arguments) =>
        Truncate($"unknown capability: {SanitizeName(requestedName)}. {Summarize(arguments)}", _summaryMaxLength);

    private static string SanitizeName(string name) =>
        new(name.Where(character => char.IsLetterOrDigit(character) || character is '_' or '-' or '.')
            .Take(_capabilityNameMaxLength)
            .ToArray());

    private static string SafeMessage(IResultBase result) =>
        string.Join(" ", result.Errors.Select(error => error.Message));

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength];

    private static string Json(object payload) => JsonSerializer.Serialize(payload, AiJson.Options);
}
