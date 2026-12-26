using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Policy;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.ListUnavailableCapabilities;

/// <summary>
/// Lists the chat capabilities the connection cannot run. The reasons are the same the executor answers, so the information agrees with a call. The
/// tenant gates were already passed when the information tool runs.
/// </summary>
public sealed class ListUnavailableCapabilitiesQueryHandler(
    IAiHostContext host,
    McpCallIdentity identity,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry,
    AiPolicyRuleSet ruleSet,
    McpToolRefusalFactory refusals) : IQueryHandler<ListUnavailableCapabilitiesQuery, IReadOnlyList<McpToolRefusal>>
{
    public async Task<Result<IReadOnlyList<McpToolRefusal>>> HandleAsync(ListUnavailableCapabilitiesQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<IReadOnlyList<McpToolRefusal>>(AiPolicyFailures.TenantNotFound(query.TenantId));
        }

        identity.EnsureEstablished();
        var policy = await policies.FindAsync(query.TenantId, cancellationToken) ?? TenantAiPolicy.Create(query.TenantId);
        var rights = await host.GetRightsAsync(cancellationToken);
        var unavailable = new List<McpToolRefusal>();
        foreach (var capability in registry.All.Where(item => item.Exposure == AiToolExposure.Chat && !item.RequiresWebSearch))
        {
            var reason = ReasonFor(policy, rights, capability);
            if (reason is not null)
            {
                unavailable.Add(refusals.Create(reason, capability.Name, capability.Family, capability.Level, query.TenantId));
            }
        }

        return Result.Ok<IReadOnlyList<McpToolRefusal>>(unavailable);
    }

    private string? ReasonFor(TenantAiPolicy policy, AiMemberRights rights, AiCapability capability)
    {
        if (!AiMcpScopes.Allows(identity.Scopes, capability.Level))
        {
            return "scope_missing";
        }

        if (policy.Evaluate(AiProviderId.ExternalMcp, AiProviderAuthMode.ExternalClient, capability.Family, capability.Level, ruleSet) == AiPolicyDecision.Forbidden)
        {
            return "forbidden_by_policy";
        }

        var requiresWrite = capability.Right == AiRequiredRight.Write;
        return AiMemberRightDecision.Decide(rights, requiresWrite) == AiPolicyDecision.Forbidden ? "insufficient_right" : null;
    }
}
