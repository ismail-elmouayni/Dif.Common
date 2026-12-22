using System.Text.Json;
using Dif.Common.AiHarness.Application.Connections.SaveAiConnection;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class SaveAiConnectionTests
{
    private const string _newKey = "sk-ant-new-5678";
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task SaveAsync_WhenNewKeyAccepted_ShouldStoreProtectedKeyAndHintOnly_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a");

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, _newKey, "model-a", 500_000, AcceptDataSharing: true));

        // Assert
        var stored = Assert.Single(scenario.Store.Connections);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.NotEqual(_newKey, stored.KeyCiphertext),
            () => Assert.Equal(_newKey, scenario.Protector.Unprotect(stored.KeyCiphertext)),
            () => Assert.Equal("5678", stored.KeyHint),
            () => Assert.Equal("model-a", stored.SelectedModelId),
            () => Assert.NotNull(stored.ConsentedAt),
            () => Assert.DoesNotContain(_newKey, JsonSerializer.Serialize(result.Value), StringComparison.Ordinal));
    }

    [Fact]
    public async Task SaveAsync_WhenProviderNotDeclared_ShouldRefuseBeforeAnyCall_AC3()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.OpenAI, _newKey, null, null, AcceptDataSharing: true));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Empty(scenario.Store.Connections),
            () => Assert.Equal(0, scenario.Adapter.ListCalls));
    }

    [Fact]
    public async Task SaveAsync_WhenProviderConnectsWithOAuth_ShouldRefuseKey_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.ExternalMcp, _newKey, null, null, AcceptDataSharing: true));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(SaveAiConnectionCommand.Provider), ((ValidationError)result.Errors[0]).PropertyName),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task SaveAsync_WhenProviderRefusesKey_ShouldStoreNothing_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithListingFailure(AiProviderErrorKind.Auth);

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, _newKey, null, null, AcceptDataSharing: true));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(SaveAiConnectionCommand.ApiKey), ((ValidationError)result.Errors[0]).PropertyName),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task SaveAsync_WhenNoConsentOnFirstSave_ShouldRefuse_AC3()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a");

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, _newKey, "model-a", null, AcceptDataSharing: false));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(SaveAiConnectionCommand.AcceptDataSharing), ((ValidationError)result.Errors[0]).PropertyName),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task SaveAsync_WhenModelNotListedForKey_ShouldRefuseAndStoreNothing_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a");

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, _newKey, "unknown-model", null, AcceptDataSharing: true));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(SaveAiConnectionCommand.ModelId), ((ValidationError)result.Errors[0]).PropertyName),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task SaveAsync_WhenModelDeniedByCatalog_ShouldRefuse_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a").WithDeniedModel("model-a");

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, _newKey, "model-a", null, AcceptDataSharing: true));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task SaveAsync_WhenOnlyModelChanges_ShouldReadListWithStoredKey_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a", "model-b").WithStoredConnection(verified: true);

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, null, "model-b", null, AcceptDataSharing: false));

        // Assert
        var stored = Assert.Single(scenario.Store.Connections);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("model-b", stored.SelectedModelId),
            () => Assert.Equal("sk-ant-stored-1234", scenario.Adapter.LastApiKey),
            () => Assert.Null(stored.ModelSupportsTools));
    }

    [Fact]
    public async Task SaveAsync_WhenOnlyModelChangesAndStoredKeyUnreadable_ShouldRefuse_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a", "model-b").WithUnreadableStoredKey();

        // Act
        var result = await scenario.SaveAsync(new SaveAiConnectionCommand(AiProviderId.Anthropic, null, "model-b", null, AcceptDataSharing: false));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(SaveAiConnectionCommand.ApiKey), ((ValidationError)result.Errors[0]).PropertyName),
            () => Assert.Equal("model-a", Assert.Single(scenario.Store.Connections).SelectedModelId));
    }
}
