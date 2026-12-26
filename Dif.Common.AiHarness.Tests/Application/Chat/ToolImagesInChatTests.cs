using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Application.Chat;

/// <summary>The images of a tool in a chat turn: shown once, bounded, never stored, and never pretended when the model cannot see them.</summary>
public class ToolImagesInChatTests
{
    private readonly AiChatFixture _fixture = new();

    [Fact]
    public async Task SendAsync_WhenToolReturnsImages_ShouldShowThemToTheModelWithoutStoringThem()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability().WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"));

        var result = await scenario.SendAsync("what is on the photos?");

        var shown = Assert.Single(scenario.Adapter.ResultsOf(1));
        var base64 = AiChatFixture.Photo().ToBase64();
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Completed, result.Value.TurnState),
            () => Assert.Equal(2, shown.Images.Count),
            () => Assert.Contains("attached", shown.ResultJson, StringComparison.Ordinal),
            () => Assert.All(scenario.Conversation!.Messages, message => Assert.DoesNotContain(base64, message.Content, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SendAsync_WhenLaterTurn_ShouldNotSendThePastImagesAgain()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability().WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"));
        await scenario.SendAsync("what is on the photos?");

        await scenario.SendAsync("thanks, and the price?");

        var past = Assert.Single(scenario.Adapter.ResultsOf(2));
        Assert.Multiple(
            () => Assert.Empty(past.Images),
            () => Assert.Contains("no longer visible", past.ResultJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenTurnLimitOfImagesReached_ShouldNotShowMore()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability(photos: 3)
            .WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"))
            .WithReply(new AiChatResponse([new AiToolCallPart("call-2", "show_photos", "{}")], AiUsage.None));

        await scenario.SendAsync("compare all the photos");

        var results = scenario.Adapter.ResultsOf(2);
        Assert.Multiple(
            () => Assert.Equal(3, results[0].Images.Count),
            () => Assert.Empty(results[1].Images),
            () => Assert.Contains("limit of images", results[1].ResultJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenModelRefusesImages_ShouldGoOnWithoutThemAndSaySo()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability().WithModelWithoutVision()
            .WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"));

        var result = await scenario.SendAsync("what is on the photos?");

        var retried = Assert.Single(scenario.Adapter.ResultsOf(2));
        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Completed, result.Value.TurnState),
            () => Assert.Equal(3, scenario.Adapter.CompleteCalls),
            () => Assert.Empty(retried.Images),
            () => Assert.Contains("could not be shown", retried.ResultJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenAdapterIgnoresImages_ShouldTellTheModelItCannotSeeThem()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability().WithAdapterThatIgnoresImages()
            .WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"));

        await scenario.SendAsync("what is on the photos?");

        var result = Assert.Single(scenario.Adapter.ResultsOf(1));
        Assert.Multiple(
            () => Assert.Empty(result.Images),
            () => Assert.Contains("could not be shown", result.ResultJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenToolReturnsTooManyImages_ShouldFailTheCall()
    {
        var scenario = _fixture.Chat().WithConversation().WithPhotoCapability(photos: 6).WithReply(ScriptedChatAdapter.ToolCall("show_photos", "{}"));

        await scenario.SendAsync("show me everything");

        var result = Assert.Single(scenario.Adapter.ResultsOf(1));
        Assert.Multiple(
            () => Assert.True(result.IsError),
            () => Assert.Empty(result.Images));
    }

    [Fact]
    public void TryCreate_WhenBytesAreNotAnImage_ShouldReturnNull() => Assert.Null(AiImage.TryCreate("<html></html>"u8.ToArray()));
}
