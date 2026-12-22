using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiMcpConnectionTests
{
    private readonly AiMcpConnectionFixture _fixture = new();

    [Fact]
    public void Grant_WhenReadOnlyScope_ShouldSucceedAndAllowReadOnly_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Connection().WithScopes(AiMcpScopes.Read);

        // Act
        var connection = scenario.Grant();

        // Assert
        Assert.Multiple(
            () => Assert.True(connection.IsSuccess),
            () => Assert.True(connection.Value.Allows(AiEffectLevel.Read)),
            () => Assert.False(connection.Value.Allows(AiEffectLevel.Validate)));
    }

    [Fact]
    public void Grant_WhenWriteScopeWithoutRead_ShouldFail_AC4_1()
    {
        // Act
        var result = _fixture.Connection().WithScopes(AiMcpScopes.Write).Grant();

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Grant_WhenUnknownScope_ShouldFail_AC4_1()
    {
        // Act
        var result = _fixture.Connection().WithScopes(AiMcpScopes.Read, "admin:all").Grant();

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Allows_WhenWriteScopeGranted_ShouldAllowWriteButNeverNotify_AC4_4()
    {
        // Arrange
        var connection = _fixture.Connection().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(connection.Allows(AiEffectLevel.Validate)),
            () => Assert.True(connection.Allows(AiEffectLevel.Propose)),
            () => Assert.False(connection.Allows(AiEffectLevel.Notify)));
    }

    [Fact]
    public void IsActive_WhenBeyondLifetime_ShouldBeFalse_AC4_5()
    {
        // Arrange
        var connection = _fixture.Connection().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(connection.IsActive(AiMcpConnectionFixture.Now.AddDays(AiMcpConnection.LifetimeDays - 1))),
            () => Assert.False(connection.IsActive(AiMcpConnectionFixture.Now.AddDays(AiMcpConnection.LifetimeDays))));
    }

    [Fact]
    public void Revoke_WhenCalledTwice_ShouldKeepFirstReasonAndInstant_AC4_5()
    {
        // Arrange
        var connection = _fixture.Connection().Build();
        var first = AiMcpConnectionFixture.Now.AddMinutes(1);

        // Act
        connection.Revoke(AiMcpRevocationReason.User, first);
        connection.Revoke(AiMcpRevocationReason.MemberRemoved, first.AddMinutes(1));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(first, connection.RevokedAt),
            () => Assert.Equal(AiMcpRevocationReason.User, connection.RevokedReason),
            () => Assert.False(connection.IsActive(first)));
    }

    [Fact]
    public void Touch_WhenEarlierInstantAfterLatest_ShouldKeepLatestUse()
    {
        // Arrange
        var connection = _fixture.Connection().Build();
        connection.Touch(AiMcpConnectionFixture.Now.AddMinutes(5));

        // Act
        connection.Touch(AiMcpConnectionFixture.Now.AddMinutes(2));

        // Assert
        Assert.Equal(AiMcpConnectionFixture.Now.AddMinutes(5), connection.LastUsedAt);
    }
}
