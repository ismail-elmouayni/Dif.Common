using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The direct session of the keyed providers: tools are the registry filtered by the effective permission; calls go to <see cref="AiToolExecutor"/>.
/// </summary>
public sealed class DirectToolSessionFactory(
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    AiProviderCatalog providers,
    IAiHostContext host,
    AiPolicyRuleSet ruleSet) : IAiToolSessionFactory
{
    public AiToolTransport Transport => AiToolTransport.Direct;

    public async Task<IAiToolSession> OpenAsync(AiTurnContext turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var rights = await host.GetRightsAsync(cancellationToken);
        return new DirectToolSession(turn, executor, registry, providers.AuthModeOf(turn.Provider), rights, ruleSet);
    }
}
