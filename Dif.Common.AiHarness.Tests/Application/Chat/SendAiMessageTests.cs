using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

public class SendAiMessageTests
{
    private readonly AiChatFixture _fixture = new();

    [Fact]
    public async Task SendAsync_WhenModelAnswersWithText_ShouldStoreUserAndAssistantMessages_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithReply(ScriptedChatAdapter.Text("Hello there."));

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.TurnStates.Completed, result.Value.TurnState),
            () => Assert.Equal([AiNames.MessageKinds.User, AiNames.MessageKinds.Assistant], result.Value.Messages.Select(message => message.Kind).ToArray()),
            () => Assert.Equal("Hello there.", result.Value.Messages[1].Content),
            () => Assert.True(scenario.UnitOfWorkSaves > 0));
    }

    [Fact]
    public async Task SendAsync_WhenModelCallsReadTool_ShouldRunThroughExecutorAndStoreCallAndResult_AC2_3()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation()
            .WithReply(ScriptedChatAdapter.ToolCall("list_items", "{\"label\":\"x\"}"))
            .WithReply(ScriptedChatAdapter.Text("Two items."));

        // Act
        var result = await scenario.SendAsync("list them");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.TurnStates.Completed, result.Value.TurnState),
            () => Assert.Equal(1, scenario.Executions),
            () => Assert.Equal(2, scenario.Adapter.CompleteCalls),
            () => Assert.Contains(result.Value.Messages, message => message.Kind == AiNames.MessageKinds.ToolCall),
            () => Assert.Contains(result.Value.Messages, message => message.Kind == AiNames.MessageKinds.ToolResult));
    }

    [Fact]
    public async Task SendAsync_WhenToolNeedsConfirmation_ShouldEndTurnAwaitingConfirmationWithoutExecuting_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithWriteCapability()
            .WithReply(ScriptedChatAdapter.ToolCall("write_item", "{\"label\":\"x\"}"));

        // Act
        var result = await scenario.SendAsync("write it");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.TurnStates.AwaitingConfirmation, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Executions),
            () => Assert.Contains(result.Value.Messages, message => message.Kind == AiNames.MessageKinds.Confirmation));
    }

    [Fact]
    public async Task SendAsync_WhenToolCallTruncated_ShouldNotRunIt_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation()
            .WithReply(ScriptedChatAdapter.ToolCall("list_items", "{\"label\":\"x\"}", truncated: true));

        // Act
        var result = await scenario.SendAsync("list them");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.LimitReached, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task SendAsync_WhenConversationExpired_ShouldRefuseWithoutModelCall_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithExpiredConversation();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ConflictError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenTextEmpty_ShouldRefuseAsInvalid_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation();

        // Act
        var result = await scenario.SendAsync("   ");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenConversationOfAnotherUser_ShouldReportNotFound_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversationOfAnotherUser();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenImpersonating_ShouldRefuse_AC4_6()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithImpersonation();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenAssistantDisabled_ShouldEndDisabledWithoutModelCall_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithPolicyDisabled();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Disabled, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls),
            () => Assert.Equal(AiNames.MessageKinds.Notice, result.Value.Messages[^1].Kind));
    }

    [Fact]
    public async Task SendAsync_WhenAssistantSuspended_ShouldEndDisabledWithoutModelCall_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithPolicySuspended();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Disabled, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenProviderNotAllowedByTenant_ShouldEndDisabled_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithProviderNotAllowed();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Disabled, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenConnectionNotUsable_ShouldEndWithoutModelCall_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithUnverifiedConnection();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.ProviderError, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenMonthlyBudgetReached_ShouldEndLimitReachedWithoutModelCall_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithBudget(budget: 100, used: 100);

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.LimitReached, result.Value.TurnState),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenProviderRefusesKey_ShouldRevokeConnectionAndEnd_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithProviderFailure(AiProviderErrorKind.Auth);

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        var connection = Assert.Single(scenario.Connections.Connections);
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.ProviderError, result.Value.TurnState),
            () => Assert.Equal(AiConnectionStatus.Revoked, connection.Status),
            () => Assert.False(connection.IsActive));
    }

    [Fact]
    public async Task SendAsync_WhenStoredKeyUnreadable_ShouldRevokeConnectionWithoutModelCall_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithUnreadableKey();

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.ProviderError, result.Value.TurnState),
            () => Assert.Equal(AiConnectionStatus.Revoked, Assert.Single(scenario.Connections.Connections).Status),
            () => Assert.Equal(0, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenProviderRateLimits_ShouldEndWithProviderErrorAndNeverSwitchProvider_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithProviderFailure(AiProviderErrorKind.RateLimited);

        // Act
        var result = await scenario.SendAsync("hi");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.ProviderError, result.Value.TurnState),
            () => Assert.Equal(1, scenario.Adapter.CompleteCalls));
    }

    [Fact]
    public async Task SendAsync_WhenTurnStarts_ShouldBuildSystemPromptWithPersonaTenantAndHostRules_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithPromptRule("Answer in French.")
            .WithReply(ScriptedChatAdapter.Text("Bonjour."));

        // Act
        await scenario.SendAsync("hi");

        // Assert
        var prompt = scenario.Adapter.Requests[0].SystemPrompt;
        Assert.Multiple(
            () => Assert.Contains("the test assistant", prompt, StringComparison.Ordinal),
            () => Assert.Contains("\"Test Company\"", prompt, StringComparison.Ordinal),
            () => Assert.Contains("Answer in French.", prompt, StringComparison.Ordinal),
            () => Assert.DoesNotContain("Compta", prompt, StringComparison.Ordinal));
    }
}
