using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Policy.UpdateAiPolicy;

/// <summary>
/// Replaces the tenant policy. Every rule must name a registered family and level, and a rejected rule leaves the policy unchanged.
/// <see cref="AllowExternalMcpClients"/> null leaves that switch unchanged. Transactional, with its audit rows.
/// </summary>
public sealed record UpdateAiPolicyCommand(
    Guid TenantId,
    bool Enabled,
    IReadOnlyList<string> AllowedProviders,
    IReadOnlyList<AiPolicyRuleDto> Rules,
    bool? AllowExternalMcpClients = null) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(UpdateAiPolicyCommand);
}
