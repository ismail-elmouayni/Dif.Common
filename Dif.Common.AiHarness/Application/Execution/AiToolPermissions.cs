using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The tools offered for one turn: every registered capability whose effective decision (policy and the member's own right, the minimum of both)
/// is not forbidden. Both transports use this list, so the model sees the same permitted set whichever path serves it. A capability that searches the
/// web is listed only when the caller says that the turn has a web search.
/// </summary>
public static class AiToolPermissions
{
    public sealed record PermittedTool(AiCapability Capability, AiPolicyDecision Decision);

    public static IReadOnlyList<PermittedTool> Permitted(
        AiCapabilityRegistry registry,
        TenantAiPolicy policy,
        AiProviderId provider,
        AiProviderAuthMode authMode,
        AiMemberRights rights,
        AiPolicyRuleSet ruleSet,
        bool webSearch = false) =>
        registry.All
            .Where(capability => IsOffered(capability, authMode) && (webSearch || !capability.RequiresWebSearch))
            .Select(capability => new PermittedTool(capability, Effective(policy, provider, authMode, capability, rights, ruleSet)))
            .Where(item => item.Decision != AiPolicyDecision.Forbidden && !(item.Capability.RequiresWebSearch && item.Decision == AiPolicyDecision.RequireConfirmation))
            .ToList();

    public static bool IsPermitted(
        AiCapabilityRegistry registry,
        TenantAiPolicy policy,
        AiProviderId provider,
        AiProviderAuthMode authMode,
        AiMemberRights rights,
        AiPolicyRuleSet ruleSet,
        string capabilityName) =>
        registry.TryGet(capabilityName, out var capability)
        && IsOffered(capability, authMode)
        && !capability.RequiresWebSearch
        && Effective(policy, provider, authMode, capability, rights, ruleSet) != AiPolicyDecision.Forbidden;

    /// <summary>
    /// The decision for one capability. An <see cref="AiToolExposure.ExternalMcpOnly"/> capability is exempt from the family and level rule (it returns no
    /// tenant data) but not from the admission gates of the tenant, which the external channel applies to every call.
    /// </summary>
    public static AiPolicyDecision Effective(
        TenantAiPolicy policy,
        AiProviderId provider,
        AiProviderAuthMode authMode,
        AiCapability capability,
        AiMemberRights rights,
        AiPolicyRuleSet ruleSet)
    {
        var policyDecision = capability.Exposure == AiToolExposure.ExternalMcpOnly
            ? (policy.Admits(provider, authMode) ? AiPolicyDecision.Allowed : AiPolicyDecision.Forbidden)
            : policy.Evaluate(provider, authMode, capability.Family, capability.Level, ruleSet);
        return AiAccessEvaluator.Effective(policyDecision, AiAccessRules.DecisionFor(rights, capability.Right == AiRequiredRight.Write));
    }

    /// <summary>Chat sessions never see an external-only capability; only the external MCP channel is offered them.</summary>
    private static bool IsOffered(AiCapability capability, AiProviderAuthMode authMode) =>
        capability.Exposure != AiToolExposure.Internal
        && (capability.Exposure == AiToolExposure.Chat || authMode == AiProviderAuthMode.ExternalClient);
}
