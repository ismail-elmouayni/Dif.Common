using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiConversationTests
{
    private readonly AiConversationFixture _fixture = new();

    [Fact]
    public void Start_WhenModelProvided_ShouldExpireAfterRetentionWindow()
    {
        // Arrange
        var conversation = _fixture.Conversation().Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(AiConversationFixture.Now.AddDays(AiConversation.RetentionDays), conversation.ExpiresAt),
            () => Assert.False(conversation.IsExpired(AiConversationFixture.Now)),
            () => Assert.True(conversation.IsExpired(conversation.ExpiresAt)));
    }

    [Fact]
    public void Start_WhenModelEmpty_ShouldFail()
    {
        // Act
        var result = AiConversation.Start(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Dif.Common.AiHarness.Domain.ValueObjects.AiProviderId.Anthropic,
            " ",
            AiConversationFixture.Now);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void IsOwnedBy_WhenAnotherTenant_ShouldBeFalse_AC2_4()
    {
        // Arrange
        var scenario = _fixture.Conversation();
        var conversation = scenario.Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.True(conversation.IsOwnedBy(scenario.UserId, scenario.TenantId)),
            () => Assert.False(conversation.IsOwnedBy(scenario.UserId, Guid.NewGuid())),
            () => Assert.False(conversation.IsOwnedBy(Guid.NewGuid(), scenario.TenantId)));
    }

    [Fact]
    public void Append_WhenUserMessageEmpty_ShouldFail()
    {
        // Arrange
        var conversation = _fixture.Conversation().Build();

        // Act
        var result = conversation.Append(Guid.NewGuid(), AiMessageKind.User, "   ", AiConversationFixture.Now);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(conversation.Messages));
    }

    [Fact]
    public void Append_WhenUserMessageTooLong_ShouldFail()
    {
        // Arrange
        var conversation = _fixture.Conversation().Build();
        var tooLong = new string('x', AiConversation.MaxUserMessageLength + 1);

        // Act
        var result = conversation.Append(Guid.NewGuid(), AiMessageKind.User, tooLong, AiConversationFixture.Now);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void Append_WhenToolResult_ShouldStoreMessageWithTenantOfConversation()
    {
        // Arrange
        var scenario = _fixture.Conversation();
        var conversation = scenario.Build();

        // Act
        var result = conversation.Append(
            Guid.NewGuid(),
            AiMessageKind.ToolResult,
            "{}",
            AiConversationFixture.Now,
            toolCallId: "call-1");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(conversation.Messages),
            () => Assert.Equal(scenario.TenantId, conversation.Messages[0].TenantId),
            () => Assert.Equal("call-1", conversation.Messages[0].ToolCallId));
    }

    [Fact]
    public void RequestStop_WhenCalledTwice_ShouldKeepFirstInstant()
    {
        // Arrange
        var conversation = _fixture.Conversation().Build();
        var first = AiConversationFixture.Now;

        // Act
        conversation.RequestStop(first);
        conversation.RequestStop(first.AddMinutes(5));

        // Assert
        Assert.Multiple(
            () => Assert.True(conversation.StopRequested),
            () => Assert.Equal(first, conversation.StopRequestedAt));
    }

    [Fact]
    public void ClearStop_WhenStopRequested_ShouldResetStopFlag()
    {
        // Arrange
        var conversation = _fixture.Conversation().Build();
        conversation.RequestStop(AiConversationFixture.Now);

        // Act
        conversation.ClearStop();

        // Assert
        Assert.False(conversation.StopRequested);
    }
}
