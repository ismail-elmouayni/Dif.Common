using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

public class AiConversationHistoryTests
{
    private static readonly DateTimeOffset _at = AiChatFixture.Now;

    [Fact]
    public void Build_WhenToolCallAndResult_ShouldPairThemAsProviderParts_AC2_3()
    {
        // Arrange
        var conversation = NewConversation();
        conversation.Append(Guid.NewGuid(), AiMessageKind.User, "question", _at);
        conversation.Append(Guid.NewGuid(), AiMessageKind.ToolCall, "{\"capability\":\"list_items\",\"arguments\":{\"label\":\"x\"}}", _at, "c1");
        conversation.Append(Guid.NewGuid(), AiMessageKind.ToolResult, "{\"capability\":\"list_items\",\"status\":\"refused\"}", _at, "c1");

        // Act
        var history = AiConversationHistory.Build(conversation.Messages, maxMessages: 40);

        // Assert
        var call = Assert.IsType<AiToolCallPart>(Assert.Single(history[1].Parts));
        var result = Assert.IsType<AiToolResultPart>(Assert.Single(history[2].Parts));
        Assert.Multiple(
            () => Assert.Equal(3, history.Count),
            () => Assert.Equal(AiChatRole.User, history[0].Role),
            () => Assert.Equal(AiChatRole.Assistant, history[1].Role),
            () => Assert.Equal("list_items", call.Name),
            () => Assert.Equal("c1", call.Id),
            () => Assert.Equal(AiChatRole.User, history[2].Role),
            () => Assert.Equal("c1", result.ToolCallId),
            () => Assert.True(result.IsError));
    }

    [Fact]
    public void Build_WhenHistoryLongerThanLimit_ShouldKeepNewestWholeTurnsOnly_AC2_2()
    {
        // Arrange
        var conversation = NewConversation();
        for (var turn = 1; turn <= 3; turn++)
        {
            conversation.Append(Guid.NewGuid(), AiMessageKind.User, $"question {turn}", _at);
            conversation.Append(Guid.NewGuid(), AiMessageKind.Assistant, $"answer {turn}", _at);
        }

        // Act
        var history = AiConversationHistory.Build(conversation.Messages, maxMessages: 2);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(2, history.Count),
            () => Assert.Equal(AiChatRole.User, history[0].Role),
            () => Assert.Equal("question 3", ((AiTextPart)history[0].Parts[0]).Text));
    }

    [Fact]
    public void Build_WhenMessagesBeforeFirstUserMessage_ShouldDropThem_AC2_2()
    {
        // Arrange
        var conversation = NewConversation();
        conversation.Append(Guid.NewGuid(), AiMessageKind.Notice, "earlier notice", _at);
        conversation.Append(Guid.NewGuid(), AiMessageKind.Assistant, "orphan answer", _at);
        conversation.Append(Guid.NewGuid(), AiMessageKind.User, "question", _at);

        // Act
        var history = AiConversationHistory.Build(conversation.Messages, maxMessages: 40);

        // Assert
        Assert.Multiple(
            () => Assert.Single(history),
            () => Assert.Equal(AiChatRole.User, history[0].Role));
    }

    private static AiConversation NewConversation() =>
        AiConversation.Start(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), AiProviderId.Anthropic, "model-a", _at).Value;
}
