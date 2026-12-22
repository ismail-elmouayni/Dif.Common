using Dif.Common.AiHarness.Domain.Conversations;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiTokenUsageTests
{
    [Theory]
    [InlineData("2026-12")]
    [InlineData("2026-01")]
    public void Create_WhenMonthIsValid_ShouldSucceed(string month)
    {
        // Act
        var result = AiTokenUsage.Create(Guid.NewGuid(), month);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(month, result.Value.Month),
            () => Assert.Equal(0, result.Value.Tokens));
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("26-12")]
    [InlineData("")]
    public void Create_WhenMonthIsInvalid_ShouldFail(string month)
    {
        // Act
        var result = AiTokenUsage.Create(Guid.NewGuid(), month);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Add_WhenNegativeTokens_ShouldFailAndKeepTotal()
    {
        // Arrange
        var usage = AiTokenUsage.Create(Guid.NewGuid(), "2026-12").Value;

        // Act
        var result = usage.Add(-1);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(0, usage.Tokens));
    }

    [Fact]
    public void IsOver_WhenUsageReachesBudget_ShouldBeTrue()
    {
        // Arrange
        var usage = AiTokenUsage.Create(Guid.NewGuid(), "2026-12").Value;
        usage.Add(100);

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(usage.IsOver(100)),
            () => Assert.False(usage.IsOver(101)),
            () => Assert.False(usage.IsOver(null)));
    }

    [Fact]
    public void MonthOf_WhenInstantGiven_ShouldUseUtcMonth()
    {
        // Act
        var month = AiTokenUsage.MonthOf(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.FromHours(-2)));

        // Assert
        Assert.Equal("2027-01", month);
    }
}
