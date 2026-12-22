using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public sealed class TenantAiPolicyFixture
{
    public static readonly AiCapabilityFamily Reading = new("Reading");
    public static readonly AiCapabilityFamily Writing = new("Writing");

    public TenantAiPolicyScenario Policy() => new();
}

/// <summary>A new policy with the default rule set; each With method states only what differs.</summary>
public sealed class TenantAiPolicyScenario
{
    private readonly TenantAiPolicy _policy = TenantAiPolicy.Create(Guid.NewGuid());
    private AiPolicyRuleSet _ruleSet = AiPolicyRuleSet.Default;

    public TenantAiPolicyScenario Enabled()
    {
        _policy.SetEnabled(true);
        return this;
    }

    public TenantAiPolicyScenario WithAllowedProvider(AiProviderId provider)
    {
        _policy.SetAllowedProviders([.. _policy.AllowedProviders, provider]);
        return this;
    }

    public TenantAiPolicyScenario WithExternalMcpAccess()
    {
        _policy.SetExternalMcpAccess(true);
        return this;
    }

    public TenantAiPolicyScenario Suspended(DateTimeOffset now)
    {
        _policy.Suspend(now);
        return this;
    }

    public TenantAiPolicyScenario WithRule(AiCapabilityFamily family, AiEffectLevel level, AiPolicyDecision decision)
    {
        _policy.SetRule(family, level, decision, _ruleSet).ThrowOnFailure();
        return this;
    }

    public TenantAiPolicyScenario WithRuleSet(AiPolicyRuleSet ruleSet)
    {
        _ruleSet = ruleSet;
        return this;
    }

    public TenantAiPolicy Build() => _policy;

    public AiPolicyRuleSet RuleSet => _ruleSet;
}

internal static class ResultFailureExtensions
{
    public static void ThrowOnFailure(this FluentResults.Result result)
    {
        if (result.IsFailed)
        {
            throw new InvalidOperationException("The scenario setup failed: " + result.Errors[0].Message);
        }
    }
}
