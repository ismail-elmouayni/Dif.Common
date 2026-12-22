using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Policy;

/// <summary>Maps the tenant policy to its Contracts. The grid lists every family and level, with a combination never set reported as forbidden.</summary>
public static class AiPolicyMapping
{
    public static AiPolicyResponse ToResponse(TenantAiPolicy policy, IEnumerable<(AiCapabilityFamily Family, AiEffectLevel Level)> combinations) =>
        new(
            policy.Enabled,
            policy.SuspendedAt,
            policy.AllowedProviders.Select(provider => provider.Value).ToList(),
            combinations
                .Select(combination => new AiPolicyRuleDto(
                    combination.Family.Name,
                    combination.Level.ToString(),
                    policy.RuleFor(combination.Family, combination.Level).ToString()))
                .ToList(),
            policy.AllowExternalMcpClients);
}
