using Dif.Common.AiHarness.Contracts;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

public class AiConversationManagementTests
{
    private readonly AiChatFixture _fixture = new();

    [Fact]
    public async Task StopAsync_WhenOwnConversation_ShouldRecordStopRequest_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation();

        // Act
        var result = await scenario.StopAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(scenario.Conversation!.StopRequested));
    }

    [Fact]
    public async Task StopAsync_WhenAnotherUsersConversation_ShouldReportNotFound_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversationOfAnotherUser();

        // Act
        var result = await scenario.StopAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.False(scenario.Conversation!.StopRequested));
    }

    [Fact]
    public async Task ListConversationsAsync_ShouldReturnOnlyCallerConversationsOfTheTenant_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation();

        // Act
        var result = await scenario.ListConversationsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(1, result.Value.TotalCount),
            () => Assert.Equal(scenario.ConversationId, result.Value.Items[0].Id),
            () => Assert.Equal(scenario.TenantId, result.Value.Items[0].TenantId));
    }

    [Fact]
    public async Task ListConversationsAsync_WhenOnlyAnotherUsersConversation_ShouldReturnEmptyPage_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversationOfAnotherUser();

        // Act
        var result = await scenario.ListConversationsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(0, result.Value.TotalCount),
            () => Assert.Empty(result.Value.Items));
    }

    [Fact]
    public async Task ListMessagesAsync_WhenOwnConversationAfterTurn_ShouldReturnItsMessages_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithReply(ScriptedChatAdapter.Text("Hi."));
        await scenario.SendAsync("hello");

        // Act
        var result = await scenario.ListMessagesAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.TotalCount),
            () => Assert.Equal(AiNames.MessageKinds.User, result.Value.Items[0].Kind));
    }

    [Fact]
    public async Task ListMessagesAsync_WhenAfterTheLastMessage_ShouldReturnNoneAndWhenBeforeTheFirst_ShouldReturnAll_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation().WithReply(ScriptedChatAdapter.Text("Hi."));
        await scenario.SendAsync("hello");
        var all = await scenario.ListMessagesAsync();
        var messages = all.Value.Items;

        // Act
        var newerThanLast = await scenario.ListMessagesAsync(messages[^1].CreatedAt);
        var newerThanFirst = await scenario.ListMessagesAsync(messages[0].CreatedAt.AddTicks(-1));

        // Assert
        Assert.Multiple(
            () => Assert.True(newerThanLast.IsSuccess),
            () => Assert.Empty(newerThanLast.Value.Items),
            () => Assert.Equal(2, newerThanFirst.Value.TotalCount));
    }

    [Fact]
    public async Task ListMessagesAsync_WhenAnotherUsersConversation_ShouldReportNotFound_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversationOfAnotherUser();

        // Act
        var result = await scenario.ListMessagesAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

    [Fact]
    public async Task DeleteAsync_WhenOwnConversation_ShouldRemoveIt_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversation();

        // Act
        var result = await scenario.DeleteAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Empty(scenario.Conversations.Conversations));
    }

    [Fact]
    public async Task DeleteAsync_WhenAnotherUsersConversation_ShouldFailAndKeepIt_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Chat().WithConversationOfAnotherUser();

        // Act
        var result = await scenario.DeleteAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Single(scenario.Conversations.Conversations));
    }

}
