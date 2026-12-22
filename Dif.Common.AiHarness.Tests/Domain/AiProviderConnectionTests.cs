using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiProviderConnectionTests
{
    private readonly AiDomainFixture _fixture = new();

    [Fact]
    public void KeyHintOf_WhenKeyLongEnough_ShouldExposeOnlyLastFourCharacters_AC3_1()
    {
        // Act
        var result = AiProviderConnection.KeyHintOf("sk-test-0000-wxyz");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("wxyz", result.Value));
    }

    [Fact]
    public void KeyHintOf_WhenKeyTooShort_ShouldFailWithInvalidKey_AC3_1()
    {
        // Act
        var result = AiProviderConnection.KeyHintOf("short");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<Dif.Common.ResultExtensions.Errors.ValidationError>(result.Errors[0]));
    }

    [Fact]
    public void Create_WhenNewKey_ShouldStartConnectingWithCiphertextAndHintOnly_AC3_1()
    {
        // Arrange
        var (connection, _) = _fixture.ProviderConnection().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(AiConnectionStatus.Connecting, connection.Status),
            () => Assert.False(connection.IsActive),
            () => Assert.Equal("wxyz", connection.KeyHint),
            () => Assert.StartsWith("ciphertext:", connection.KeyCiphertext),
            () => Assert.DoesNotContain("sk-test", connection.KeyCiphertext));
    }

    [Fact]
    public void Activate_WhenNotVerified_ShouldFailAndStayInactive_AC3_4()
    {
        // Arrange
        var (connection, _) = _fixture.ProviderConnection().Build();

        // Act
        var result = connection.Activate();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.False(connection.IsActive));
    }

    [Fact]
    public void Activate_WhenVerifiedWithToolsAndConsented_ShouldBecomeUsable_AC3_4()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();
        connection.RecordTestResult(AiConnectionStatus.Connected, true, now);

        // Act
        var result = connection.Activate();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(connection.IsUsable));
    }

    [Fact]
    public void Activate_WhenNoConsent_ShouldRefuseWithConsentRequired_AC3_4()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().WithoutConsent().Build();
        connection.RecordTestResult(AiConnectionStatus.Connected, true, now);

        // Act
        var result = connection.Activate();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.False(connection.IsActive));
    }

    [Fact]
    public void MarkRevoked_WhenActiveConnection_ShouldExposeRevokedStateAndDeactivate_AC3()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();
        connection.RecordTestResult(AiConnectionStatus.Connected, true, now);
        connection.Activate();

        // Act
        connection.MarkRevoked(now);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiConnectionStatus.Revoked, connection.Status),
            () => Assert.False(connection.IsActive),
            () => Assert.False(connection.IsUsable));
    }

    [Fact]
    public void ReplaceKey_WhenVerified_ShouldResetVerificationAndListedModels_AC3()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();
        connection.ReplaceListedModels(["model-a"], now);
        connection.RecordTestResult(AiConnectionStatus.Connected, true, now);

        // Act
        var result = connection.ReplaceKey("ciphertext-2", "9999");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiConnectionStatus.Connecting, connection.Status),
            () => Assert.Null(connection.ModelSupportsTools),
            () => Assert.Empty(connection.ListedModels),
            () => Assert.Equal("9999", connection.KeyHint));
    }

    [Fact]
    public void RecordTestResult_WhenToolVerdictOnNonConnectedStatus_ShouldBeRefused_AC3()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();

        // Act
        var result = connection.RecordTestResult(AiConnectionStatus.ProviderError, true, now);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void SelectModel_WhenModelProbedBefore_ShouldRestoreItsVerdict_AC3_4()
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();
        connection.ReplaceListedModels(["model-a", "model-b"], now);
        connection.RecordModelProbe("model-b", true, now);

        // Act
        connection.SelectModel("model-b");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("model-b", connection.SelectedModelId),
            () => Assert.Equal(AiConnectionStatus.Connected, connection.Status),
            () => Assert.True(connection.ModelSupportsTools));
    }

    [Theory]
    [InlineData(AiConnectionStatus.ModelUnavailable)]
    [InlineData(AiConnectionStatus.ProviderError)]
    public void RecordTestResult_WhenStatusIsAFailureState_ShouldExposeTheStateAndStayUnusable_AC3(AiConnectionStatus status)
    {
        // Arrange
        var (connection, now) = _fixture.ProviderConnection().Build();

        // Act
        connection.RecordTestResult(status, supportsTools: null, now);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(status, connection.Status),
            () => Assert.False(connection.IsUsable));
    }
}
