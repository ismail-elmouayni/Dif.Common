using Dif.Common.AiHarness.Application.Capabilities;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiToolErrorTests
{
    [Theory]
    [InlineData(AiToolError.ToolUnavailableCode, true)]
    [InlineData(AiToolError.InterruptedCode, true)]
    [InlineData(AiToolError.TimeoutCode, true)]
    [InlineData(AiToolError.InvalidArgumentsCode, false)]
    [InlineData(AiToolError.MissingArgumentCode, false)]
    public void IsRetryable_WhenCode_ShouldOnlyAllowTransientFailures_AC2_3(string code, bool expected)
    {
        // Act & Assert
        Assert.Equal(expected, AiToolError.IsRetryable(code));
    }

    [Fact]
    public void ToPayload_WhenRefused_ShouldKeepStatusReasonCodeAndRetryFlag()
    {
        // Arrange
        var error = AiToolError.InvalidArguments("pageSize must be a number.");

        // Act
        var payload = error.ToPayload("invalid_arguments");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("refused", payload["status"]!.GetValue<string>()),
            () => Assert.Equal("invalid_arguments", payload["reason"]!.GetValue<string>()),
            () => Assert.False(payload["retryable"]!.GetValue<bool>()));
    }
}
