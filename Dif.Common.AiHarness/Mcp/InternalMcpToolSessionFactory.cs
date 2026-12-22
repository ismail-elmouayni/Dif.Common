using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// Opens the internal MCP session of a platform-managed turn. The listed tools are the policy and right intersection the direct session uses, and
/// each call runs through the same executor as the keyed providers.
/// </summary>
public sealed class InternalMcpToolSessionFactory(
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    IAiHostContext host,
    AiToolResultLedger ledger,
    AiPolicyRuleSet ruleSet,
    TimeProvider clock) : IAiToolSessionFactory
{
    public AiToolTransport Transport => AiToolTransport.Mcp;

    public async Task<IAiToolSession> OpenAsync(AiTurnContext turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var rights = await host.GetRightsAsync(cancellationToken);
        var permitted = AiToolPermissions.Permitted(registry, turn.Policy, turn.Provider, AiProviderAuthMode.PlatformManaged, rights, ruleSet)
            .Select(item => item.Capability)
            .ToList();
        return await McpToolSession.OpenAsync(turn, permitted, executor, ledger, clock, cancellationToken);
    }
}
