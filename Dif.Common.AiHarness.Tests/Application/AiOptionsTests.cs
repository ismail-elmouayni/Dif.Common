using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiOptionsTests
{
    private readonly AiOptionsFixture _fixture = new();

    [Fact]
    public void ValidateMcp_WhenDisabled_ShouldNotCheckAnything_AC4_7()
    {
        // Act
        var errors = _fixture.Mcp().Disabled().WithPublicBaseUrl("not a url").Validate();

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateMcp_WhenPublicUrlIsPlainHttpOnRequiredHttps_ShouldReportIt_AC4_1()
    {
        // Act
        var errors = _fixture.Mcp().WithPublicBaseUrl("http://mcp.example.test").Validate();

        // Assert
        Assert.Contains(errors, error => error.Contains("PublicBaseUrl must use HTTPS", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateMcp_WhenResultLimitNotBelowMaxResultBytes_ShouldReportIt_AC4_7()
    {
        // Act
        var errors = _fixture.Mcp().WithToolResultMaxChars(200_000).Validate();

        // Assert
        Assert.Contains(errors, error => error.Contains("ToolResultMaxChars must be below", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateMcp_WhenDefaults_ShouldBeValid_AC4_7()
    {
        // Act
        var errors = _fixture.Mcp().Validate();

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void BuildRuleSet_WhenNoOverride_ShouldKeepDefaultRules_AC5_2()
    {
        // Act
        var ruleSet = _fixture.Policy().Build();

        // Assert
        Assert.Multiple(
            () => Assert.False(ruleSet.IsAvailable(AiEffectLevel.Notify)),
            () => Assert.True(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Transmit)));
    }

    [Fact]
    public void BuildRuleSet_WhenHostReplacesConfirmedLevels_ShouldUseHostRules_AC5_2()
    {
        // Act
        var ruleSet = _fixture.Policy().WithAlwaysConfirm(AiEffectLevel.Prepare).Build();

        // Assert
        Assert.Multiple(
            () => Assert.True(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Prepare)),
            () => Assert.False(ruleSet.IsAlwaysConfirmed(AiEffectLevel.Transmit)));
    }

    [Fact]
    public void Register_WhenSameProviderTwice_ShouldThrow_AC3_3()
    {
        // Arrange
        var scenario = _fixture.Providers().WithProvider(AiProviderRegistrationsScenario.Custom("CustomOne"));

        // Act & Assert
        Assert.Throws<ArgumentException>(() => scenario.WithProvider(AiProviderRegistrationsScenario.Custom("customone")).Build());
    }
}
