using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class TenantAiPolicyTests
{
    private readonly TenantAiPolicyFixture _fixture = new();

    [Fact]
    public void Create_WhenNewPolicy_ShouldGrantNothingByDefault_AC5_4()
    {
        // Arrange
        var policy = _fixture.Policy().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.False(policy.IsOperational),
            () => Assert.Equal(AiPolicyDecision.Forbidden, policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default)));
    }

    [Fact]
    public void Evaluate_WhenEnabledProviderAllowedAndRuleAllowed_ShouldAllow_AC5_4()
    {
        // Arrange
        var policy = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.Anthropic)
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed)
            .Build();

        // Act
        var decision = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);

        // Assert
        Assert.Equal(AiPolicyDecision.Allowed, decision);
    }

    [Fact]
    public void Evaluate_WhenProviderNotAllowed_ShouldForbidEvenWithAllowedRule_AC3_4()
    {
        // Arrange
        var policy = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.OpenAI)
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed)
            .Build();

        // Act
        var decision = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);

        // Assert
        Assert.Equal(AiPolicyDecision.Forbidden, decision);
    }

    [Fact]
    public void SetRule_WhenValidateAllowed_ShouldBeRefused_AC5_2()
    {
        // Arrange
        var policy = _fixture.Policy().Build();

        // Act
        var result = policy.SetRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.Allowed, AiPolicyRuleSet.Default);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(policy.Rules));
    }

    [Fact]
    public void SetRule_WhenTransmitAllowed_ShouldBeRefused_AC5_2()
    {
        // Arrange
        var policy = _fixture.Policy().Build();

        // Act
        var result = policy.SetRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Transmit, AiPolicyDecision.Allowed, AiPolicyRuleSet.Default);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void SetRule_WhenNotifyLevel_ShouldBeRefusedAsUnavailable_AC5_2()
    {
        // Arrange
        var policy = _fixture.Policy().Build();

        // Act
        var result = policy.SetRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Notify, AiPolicyDecision.Forbidden, AiPolicyRuleSet.Default);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Evaluate_WhenValidateRequireConfirmation_ShouldKeepConfirmation_AC5_2()
    {
        // Arrange
        var policy = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.Anthropic)
            .WithRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Validate, AiPolicyDecision.RequireConfirmation)
            .Build();

        // Act
        var decision = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Writing, AiEffectLevel.Validate, AiPolicyRuleSet.Default);

        // Assert
        Assert.Equal(AiPolicyDecision.RequireConfirmation, decision);
    }

    [Fact]
    public void SetRule_WhenFamilyConfirmationOverrideAllowed_ShouldBeRefused_AC5_2()
    {
        // Arrange
        var ruleSet = new AiPolicyRuleSet(
            [AiEffectLevel.Notify],
            [AiEffectLevel.Validate, AiEffectLevel.Transmit],
            [(TenantAiPolicyFixture.Reading, AiEffectLevel.Prepare)]);
        var policy = _fixture.Policy().Enabled().WithRuleSet(ruleSet).Build();

        // Act
        var allowed = policy.SetRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Prepare, AiPolicyDecision.Allowed, ruleSet);
        var otherFamily = policy.SetRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Prepare, AiPolicyDecision.Allowed, ruleSet);

        // Assert
        Assert.Multiple(
            () => Assert.True(allowed.IsFailed),
            () => Assert.True(otherFamily.IsSuccess));
    }

    [Fact]
    public void Evaluate_WhenFamilyConfirmationOverride_ShouldCapAllowedAtConfirmation_AC5_2()
    {
        // Arrange
        var ruleSet = new AiPolicyRuleSet(
            [AiEffectLevel.Notify],
            [AiEffectLevel.Validate, AiEffectLevel.Transmit],
            [(TenantAiPolicyFixture.Reading, AiEffectLevel.Prepare)]);
        var policy = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.Anthropic)
            .WithRuleSet(ruleSet)
            .WithRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Prepare, AiPolicyDecision.Allowed)
            .Build();

        // Act
        var confirmed = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Writing, AiEffectLevel.Prepare, ruleSet);
        var otherFamily = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Prepare, ruleSet);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiPolicyDecision.Forbidden, otherFamily),
            () => Assert.Equal(AiPolicyDecision.Allowed, confirmed));
    }

    [Fact]
    public void Suspend_WhenOperational_ShouldForbidUntilResumed_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.Anthropic)
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed);
        var policy = scenario.Build();

        // Act
        policy.Suspend(DateTimeOffset.UnixEpoch);
        var suspended = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);
        policy.Resume();
        var resumed = policy.Evaluate(AiProviderId.Anthropic, AiProviderAuthMode.UserApiKey, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiPolicyDecision.Forbidden, suspended),
            () => Assert.Equal(AiPolicyDecision.Allowed, resumed));
    }

    [Fact]
    public void Evaluate_WhenExternalClientWithoutSwitch_ShouldForbid_AC4_2()
    {
        // Arrange
        var policy = _fixture.Policy()
            .Enabled()
            .WithAllowedProvider(AiProviderId.Anthropic)
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed)
            .Build();

        // Act
        var decision = policy.Evaluate(AiProviderId.ExternalMcp, AiProviderAuthMode.ExternalClient, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);

        // Assert
        Assert.Equal(AiPolicyDecision.Forbidden, decision);
    }

    [Fact]
    public void ReplaceRules_WhenOneRuleInvalid_ShouldKeepPreviousRules_AC5_2()
    {
        // Arrange
        var policy = _fixture.Policy()
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed)
            .Build();
        var candidates = new[]
        {
            new AiPolicyRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Prepare, AiPolicyDecision.Allowed),
            new AiPolicyRule(TenantAiPolicyFixture.Writing, AiEffectLevel.Transmit, AiPolicyDecision.Allowed),
        };

        // Act
        var result = policy.ReplaceRules(candidates, AiPolicyRuleSet.Default);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Single(policy.Rules),
            () => Assert.Equal(AiPolicyDecision.Allowed, policy.RuleFor(TenantAiPolicyFixture.Reading, AiEffectLevel.Read)));
    }

    [Fact]
    public void SetEnabled_WhenMutated_ShouldBumpVersion()
    {
        // Arrange
        var policy = _fixture.Policy().Build();

        // Act
        policy.SetEnabled(true);

        // Assert
        Assert.Equal(1, policy.Version);
    }

    [Fact]
    public void Evaluate_WhenExternalClientAccessOpened_ShouldFollowRules_AC4_2()
    {
        // Arrange
        var policy = _fixture.Policy()
            .Enabled()
            .WithExternalMcpAccess()
            .WithRule(TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyDecision.Allowed)
            .Build();

        // Act
        var decision = policy.Evaluate(AiProviderId.ExternalMcp, AiProviderAuthMode.ExternalClient, TenantAiPolicyFixture.Reading, AiEffectLevel.Read, AiPolicyRuleSet.Default);

        // Assert
        Assert.Equal(AiPolicyDecision.Allowed, decision);
    }

    [Theory]
    [InlineData(AiPolicyDecision.Forbidden, AiPolicyDecision.Allowed, AiPolicyDecision.Forbidden)]
    [InlineData(AiPolicyDecision.Allowed, AiPolicyDecision.RequireConfirmation, AiPolicyDecision.RequireConfirmation)]
    [InlineData(AiPolicyDecision.Allowed, AiPolicyDecision.Allowed, AiPolicyDecision.Allowed)]
    public void Effective_WhenPolicyAndUserRight_ShouldKeepTheMostRestrictive(AiPolicyDecision policy, AiPolicyDecision user, AiPolicyDecision expected)
    {
        // Act & Assert
        Assert.Equal(expected, AiAccessEvaluator.Effective(policy, user));
    }
}
