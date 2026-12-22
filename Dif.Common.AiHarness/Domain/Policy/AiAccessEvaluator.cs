using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Domain.Policy;

/// <summary>
/// Combines the tenant policy with the caller's own right. The effective decision is the most restrictive of the two, so the assistant never
/// receives a right the user lacks and a policy can never widen a user's rights.
/// </summary>
public static class AiAccessEvaluator
{
    public static AiPolicyDecision Effective(AiPolicyDecision policyDecision, AiPolicyDecision userAllows) =>
        (AiPolicyDecision)Math.Min((int)policyDecision, (int)userAllows);
}
