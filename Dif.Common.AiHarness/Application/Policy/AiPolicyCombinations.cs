using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Policy;

/// <summary>
/// The family and level pairs that have a registered capability offered to a user. Internal capabilities are never offered to a chat or a client, so
/// they never add a row to the policy grid of the administrator.
/// </summary>
public static class AiPolicyCombinations
{
    public static IReadOnlyList<(AiCapabilityFamily Family, AiEffectLevel Level)> From(AiCapabilityRegistry registry) =>
        registry.All
            .Where(capability => capability.Exposure != AiToolExposure.Internal)
            .Select(capability => (capability.Family, capability.Level))
            .Distinct()
            .OrderBy(combination => combination.Family.Name, StringComparer.Ordinal)
            .ThenBy(combination => combination.Level)
            .ToList();
}
