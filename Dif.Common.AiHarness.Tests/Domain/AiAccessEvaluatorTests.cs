using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiAccessEvaluatorTests
{
    [Fact]
    public void Effective_WhenPolicyForbids_ShouldForbidWhateverTheUserAllows_AC5_4()
    {
        var decision = AiAccessEvaluator.Effective(AiPolicyDecision.Forbidden, AiPolicyDecision.Allowed);

        Assert.Equal(AiPolicyDecision.Forbidden, decision);
    }

    [Fact]
    public void Effective_WhenPolicyAndUserAllow_ShouldAllow_AC5_4()
    {
        var decision = AiAccessEvaluator.Effective(AiPolicyDecision.Allowed, AiPolicyDecision.Allowed);

        Assert.Equal(AiPolicyDecision.Allowed, decision);
    }

    [Fact]
    public void Effective_WhenPolicyRequiresConfirmation_ShouldNeverRaiseItToAllowed_AC5_2()
    {
        var decision = AiAccessEvaluator.Effective(AiPolicyDecision.RequireConfirmation, AiPolicyDecision.Allowed);

        Assert.Equal(AiPolicyDecision.RequireConfirmation, decision);
    }

    [Fact]
    public void Effective_WhenUserForbids_ShouldForbidEvenWhenThePolicyAllows_AC5_4()
    {
        var decision = AiAccessEvaluator.Effective(AiPolicyDecision.Allowed, AiPolicyDecision.Forbidden);

        Assert.Equal(AiPolicyDecision.Forbidden, decision);
    }
}
