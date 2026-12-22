using Dif.Common.AiHarness.Application.Providers;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiKeyRulesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short")]
    [InlineData("has space in the middle")]
    public void Normalize_WhenObviouslyNotAKey_ShouldFail_AC3_1(string key)
    {
        // Act
        var result = AiApiKeyRules.Normalize(key);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Normalize_WhenKeyHasSurroundingSpaces_ShouldTrimIt_AC3_1()
    {
        // Act
        var result = AiApiKeyRules.Normalize("  sk-test-0000-wxyz  ");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("sk-test-0000-wxyz", result.Value));
    }

    [Fact]
    public void Redact_WhenSecretAppearsInDiagnostic_ShouldMaskIt_AC3_2()
    {
        // Act
        var redacted = AiSecretRedactor.Redact("error for key sk-test-0000-wxyz at provider", "sk-test-0000-wxyz", null, "");

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain("sk-test-0000-wxyz", redacted, StringComparison.Ordinal),
            () => Assert.Contains(AiSecretRedactor.Mask, redacted, StringComparison.Ordinal));
    }
}
