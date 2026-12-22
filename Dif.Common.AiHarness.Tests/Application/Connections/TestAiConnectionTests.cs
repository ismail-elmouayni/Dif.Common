using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class TestAiConnectionTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task TestAsync_WhenModelCallsProbeTool_ShouldStoreCompatibleVerdict_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithStoredConnection();

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        var stored = Assert.Single(scenario.Store.Connections);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiConnectionStatus.Connected.ToString(), result.Value.Status),
            () => Assert.Equal(AiModelCompatibility.Compatible.ToString(), result.Value.Compatibility),
            () => Assert.Equal(AiModelCompatibility.Compatible, stored.CompatibilityOf("model-a")),
            () => Assert.True(stored.ModelSupportsTools));
    }

    [Fact]
    public async Task TestAsync_WhenModelDoesNotCallTools_ShouldStoreIncompatibleVerdict_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithStoredConnection().WithModelsNotCallingTools();

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        var stored = Assert.Single(scenario.Store.Connections);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiModelCompatibility.Incompatible.ToString(), result.Value.Compatibility),
            () => Assert.False(stored.ModelSupportsTools));
    }

    [Fact]
    public async Task TestAsync_WhenKeyRefused_ShouldMarkConnectionRevoked_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithStoredConnection().WithListingFailure(AiProviderErrorKind.Auth);

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiConnectionStatus.Revoked.ToString(), result.Value.Status),
            () => Assert.False(Assert.Single(scenario.Store.Connections).IsActive));
    }

    [Fact]
    public async Task TestAsync_WhenProviderRateLimits_ShouldMarkProviderError_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithStoredConnection().WithListingFailure(AiProviderErrorKind.RateLimited);

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Equal(AiConnectionStatus.ProviderError.ToString(), result.Value.Status);
    }

    [Fact]
    public async Task TestAsync_WhenModelNotListedForKey_ShouldReportModelUnavailable_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-b").WithStoredConnection(listed: false);

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiConnectionStatus.ModelUnavailable.ToString(), result.Value.Status),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task TestAsync_WhenStoredKeyUnreadable_ShouldMarkConnectionRevoked_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithUnreadableStoredKey();

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiConnectionStatus.Revoked.ToString(), result.Value.Status),
            () => Assert.Equal(0, scenario.Adapter.ListCalls));
    }

    [Fact]
    public async Task TestAsync_WhenNoConnection_ShouldFailNotFound_AC3()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public async Task TestAsync_WhenProviderErrorEchoesTheStoredKey_ShouldNotReturnTheKey_AC3_2()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithStoredConnection()
            .WithListingFailure(AiProviderErrorKind.Auth)
            .WithListingDiagnostic("upstream rejected the key sk-ant-stored-1234");

        // Act
        var result = await scenario.TestAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.DoesNotContain("sk-ant-stored-1234", System.Text.Json.JsonSerializer.Serialize(result.Value), StringComparison.Ordinal));
    }
}
