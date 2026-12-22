using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

public class StartAiConversationTests
{
    private readonly AiChatFixture _fixture = new();

    [Fact]
    public async Task StartAsync_WhenActiveVerifiedConnection_ShouldCreateConversationFrozenToModel_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat();

        // Act
        var result = await scenario.StartAsync();

        // Assert
        var stored = Assert.Single(scenario.Conversations.Conversations);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("Anthropic", result.Value.Provider),
            () => Assert.Equal("model-a", result.Value.ModelId),
            () => Assert.Equal(scenario.UserId, stored.UserId),
            () => Assert.Equal(result.Value.Id, stored.Id));
    }

    [Fact]
    public async Task StartAsync_WhenNoUsableConnection_ShouldRefuseWithConflict_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithUnverifiedConnection();

        // Act
        var result = await scenario.StartAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ConflictError>(result.Errors[0]),
            () => Assert.Empty(scenario.Conversations.Conversations));
    }

    [Fact]
    public async Task StartAsync_WhenProviderNotDeclared_ShouldRefuseAsInvalid_AC3_3()
    {
        // Arrange
        var scenario = _fixture.Chat();

        // Act
        var result = await scenario.StartAsync("OpenAI");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Empty(scenario.Conversations.Conversations));
    }
}
