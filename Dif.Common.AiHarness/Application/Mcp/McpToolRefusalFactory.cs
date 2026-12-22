using System.Globalization;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// Turns the executor's stable reason into the public refusal of an external client. Pure: it reads the capability name, family and level, the tenant
/// identifier (for the links) and the host screen addresses. It never receives tenant data, another member's data or model text. The messages come
/// from <c>ServerTexts.resx</c> in <see cref="AiServerTexts.DefaultCulture"/>: MCP has no culture negotiation.
/// </summary>
public sealed class McpToolRefusalFactory(IAiScreenUrls screens)
{
    public McpToolRefusal Create(
        string reason,
        string capabilityName,
        AiCapabilityFamily? family,
        AiEffectLevel? level,
        Guid tenantId,
        Guid? pendingActionId = null,
        int? retryAfterSeconds = null,
        string? argumentErrors = null)
    {
        var capability = new McpRefusalCapability(capabilityName, family?.Name ?? string.Empty, level?.ToString() ?? string.Empty);
        var policyLink = screens.TenantPolicyPage(tenantId);
        var membersLink = screens.TenantMembersPage(tenantId);
        var accountLink = screens.AccountAssistantPage();

        return reason switch
        {
            "mcp_not_allowed" => Build(
                McpRefusalCodes.PolicyDenied, capability, "mcp_access", McpWhoCanGrant.TenantOwner, policyLink,
                Text("Mcp.Refusal.PolicyMcpNotAllowed")),
            "forbidden_by_policy" or "provider_not_allowed" => Build(
                McpRefusalCodes.PolicyDenied, capability, "policy_rule", McpWhoCanGrant.TenantOwner, policyLink,
                Text("Mcp.Refusal.PolicyRule")),
            "insufficient_right" => Build(
                McpRefusalCodes.MemberRightMissing, capability, "member_right", McpWhoCanGrant.TenantAdministrator, membersLink,
                Text("Mcp.Refusal.InsufficientRight")),
            "scope_missing" => Build(
                McpRefusalCodes.MemberRightMissing, capability, "mcp_scope", McpWhoCanGrant.UserInClient, accountLink,
                Text("Mcp.Refusal.ScopeMissing")),
            "ai_suspended" => Build(
                McpRefusalCodes.AssistantSuspended, capability, "assistant_active", McpWhoCanGrant.TenantOwner, policyLink,
                Text("Mcp.Refusal.AssistantSuspended")),
            "ai_disabled" => Build(
                McpRefusalCodes.AssistantDisabled, capability, "assistant_enabled", McpWhoCanGrant.TenantOwner, policyLink,
                Text("Mcp.Refusal.AssistantDisabled")),
            "awaiting_confirmation" when pendingActionId is { } actionId => Confirmation(capability, tenantId, actionId),
            McpRefusalCodes.ConnectionRevoked or "connection_not_found" or "connection_expired" or "connection_inactive" => Build(
                McpRefusalCodes.ConnectionRevoked, capability, "connection", McpWhoCanGrant.UserInClient, accountLink,
                Text("Mcp.Refusal.ConnectionRevoked")),
            "forbidden" or "impersonation" => Build(
                McpRefusalCodes.MemberRightMissing, capability, "member_right", McpWhoCanGrant.TenantAdministrator, membersLink,
                Text("Mcp.Refusal.MemberRightMissing")),
            "tenant_access_lost" or McpRefusalCodes.TenantAccessLost => Build(
                McpRefusalCodes.TenantAccessLost, capability, "tenant_membership", McpWhoCanGrant.TenantOwner, accountLink,
                Text("Mcp.Refusal.TenantAccessLost")),
            McpRefusalCodes.RateLimited => new McpToolRefusal(
                McpRefusalCodes.RateLimited,
                capability,
                "call_rate",
                McpWhoCanGrant.UserInClient,
                string.Empty,
                Text("Mcp.Refusal.RateLimited", retryAfterSeconds ?? 60),
                RetryAfterSeconds: retryAfterSeconds ?? 60),
            McpRefusalCodes.ResultTooLarge => Build(
                McpRefusalCodes.ResultTooLarge, capability, string.Empty, McpWhoCanGrant.UserInClient, string.Empty,
                Text("Mcp.Refusal.ResultTooLarge")),
            McpRefusalCodes.InvalidArguments => Build(
                McpRefusalCodes.InvalidArguments, capability, string.Empty, McpWhoCanGrant.UserInClient, string.Empty,
                string.IsNullOrWhiteSpace(argumentErrors)
                    ? Text("Mcp.Refusal.InvalidArguments")
                    : Text("Mcp.Refusal.InvalidArgumentsDetail", argumentErrors)),
            McpRefusalCodes.UnknownCapability => Build(
                McpRefusalCodes.UnknownCapability, capability, string.Empty, McpWhoCanGrant.UserInClient, string.Empty,
                Text("Mcp.Refusal.UnknownCapability")),
            _ => Build(
                McpRefusalCodes.ToolUnavailable, capability, string.Empty, McpWhoCanGrant.UserInClient, string.Empty,
                Text("Mcp.Refusal.ToolUnavailable")),
        };
    }

    private static string Text(string key) => AiServerTexts.Get(key, AiServerTexts.DefaultCulture);

    private static string Text(string key, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, Text(key), arguments);

    private static McpToolRefusal Build(
        string code,
        McpRefusalCapability capability,
        string missingAuthorization,
        McpWhoCanGrant whoCanGrant,
        string link,
        string message) =>
        new(code, capability, missingAuthorization, whoCanGrant, link, message);

    private McpToolRefusal Confirmation(McpRefusalCapability capability, Guid tenantId, Guid actionId)
    {
        var confirmationUrl = screens.ConfirmationPage(tenantId, actionId);
        return new McpToolRefusal(
            McpRefusalCodes.ConfirmationRequired,
            capability,
            "human_confirmation",
            McpWhoCanGrant.UserInClient,
            confirmationUrl,
            Text("Mcp.Refusal.ConfirmationRequired"),
            PendingActionId: actionId,
            ConfirmationUrl: confirmationUrl);
    }
}
