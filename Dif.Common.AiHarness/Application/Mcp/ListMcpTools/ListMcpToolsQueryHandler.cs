using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Policy;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.ListMcpTools;

/// <summary>
/// The permitted tools within the scopes of the connection, the same set the executor applies to a call. When the tenant gates are closed, the client
/// sees only the information tool, which then explains what to enable.
/// </summary>
public sealed class ListMcpToolsQueryHandler(
    IAiHostContext host,
    McpCallIdentity identity,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry,
    AiPolicyRuleSet ruleSet,
    AiMcpOptions options) : IQueryHandler<ListMcpToolsQuery, IReadOnlyList<McpToolDescriptor>>
{
    public async Task<Result<IReadOnlyList<McpToolDescriptor>>> HandleAsync(ListMcpToolsQuery query, CancellationToken cancellationToken)
    {
        identity.EnsureEstablished();
        if (host.TenantId != identity.TenantId)
        {
            return Result.Fail<IReadOnlyList<McpToolDescriptor>>(new Error("The tenant of this call is no longer established.").WithMetadata("ErrorType", "Unauthorized"));
        }

        var policy = await policies.FindAsync(identity.TenantId, cancellationToken) ?? TenantAiPolicy.Create(identity.TenantId);
        var rights = await host.GetRightsAsync(cancellationToken);
        if (!policy.Admits(AiProviderId.ExternalMcp, AiProviderAuthMode.ExternalClient) || !rights.CanRead)
        {
            return Result.Ok(InformationToolOnly());
        }

        var tools = AiToolPermissions.Permitted(registry, policy, AiProviderId.ExternalMcp, AiProviderAuthMode.ExternalClient, rights, ruleSet)
            .Where(item => AiMcpScopes.Allows(identity.Scopes, item.Capability.Level))
            .Select(item => Describe(item.Capability))
            .ToList();
        return Result.Ok<IReadOnlyList<McpToolDescriptor>>(tools);
    }

    private IReadOnlyList<McpToolDescriptor> InformationToolOnly() =>
        registry.TryGet(McpToolNames.InformationTool, out var information) ? [Describe(information)] : [];

    /// <summary>The schema of the external channel carries the page-size profile of the MCP limits, the one the executor validates with.</summary>
    private McpToolDescriptor Describe(AiCapability capability)
    {
        var paging = new AiPagingProfile(options.Limits.ToolPageSize, options.Limits.ToolMaxPageSize);
        return new McpToolDescriptor(capability.Name, paging.AdaptText(capability.Description), paging.AdaptSchema(capability.InputSchema), capability.Level);
    }
}
