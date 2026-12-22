using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Domain.Policy;

/// <summary>One rule of the tenant policy. A family and level without a rule is <see cref="AiPolicyDecision.Forbidden"/>.</summary>
public sealed record AiPolicyRule(AiCapabilityFamily Family, AiEffectLevel Level, AiPolicyDecision Decision);
