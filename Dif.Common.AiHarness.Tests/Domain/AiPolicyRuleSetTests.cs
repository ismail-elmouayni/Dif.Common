using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiPolicyRuleSetTests
{
    private readonly AiDomainFixture _fixture = new();

    [Fact]
    public void Default_WhenNoRuleConfigured_ShouldMakeNotifyUnavailableAndConfirmValidateAndTransmit()
    {
        // Arrange
        var ruleSet = _fixture.RuleSet().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.False(ruleSet.IsAvailable(AiEffectLevel.Notify)),
            () => Assert.True(ruleSet.IsAvailable(AiEffectLevel.Read)),
            () => Assert.True(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Validate)),
            () => Assert.True(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Transmit)),
            () => Assert.False(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Prepare)));
    }

    [Fact]
    public void RequiresConfirmation_WhenFamilyOverrideConfigured_ShouldRequireConfirmationOnlyForThatFamily()
    {
        // Arrange
        var family = new AiCapabilityFamily("Reading");
        var other = new AiCapabilityFamily("Writing");
        var ruleSet = _fixture.RuleSet()
            .WithFamilyConfirmation(family, AiEffectLevel.Prepare)
            .Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(ruleSet.RequiresConfirmation(family, AiEffectLevel.Prepare)),
            () => Assert.False(ruleSet.RequiresConfirmation(other, AiEffectLevel.Prepare)),
            () => Assert.True(ruleSet.RequiresConfirmation(other, AiEffectLevel.Transmit)));
    }

    [Fact]
    public void Build_WhenCustomLevelsConfigured_ShouldUseHostRules()
    {
        // Arrange
        var ruleSet = _fixture.RuleSet()
            .WithCustomLevels(unavailable: [AiEffectLevel.Read], alwaysConfirmed: [AiEffectLevel.Propose])
            .Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.False(ruleSet.IsAvailable(AiEffectLevel.Read)),
            () => Assert.True(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Propose)),
            () => Assert.True(ruleSet.IsAvailable(AiEffectLevel.Notify)));
    }
}
