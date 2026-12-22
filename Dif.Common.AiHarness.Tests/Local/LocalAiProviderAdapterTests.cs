using Dif.Common.AiHarness.Application.Providers;

namespace Dif.Common.AiHarness.Tests.Local;

/// <summary>The local adapter speaks the engine's completions protocol with no credential, strips hidden reasoning, and refuses a user key.</summary>
public sealed class LocalAiProviderAdapterTests
{
    private readonly LocalAiReplayFixture _fixture = new();

    [Fact]
    public async Task ListModelIdsAsync_WhenEngineListsModels_ShouldReturnTheIds_AC3_5()
    {
        var scenario = _fixture.Adapter().Replying(200, """{"data":[{"id":"local-model@sha256:abc123"}]}""");

        var models = await scenario.ListModelsAsync();

        Assert.Multiple(
            () => Assert.Equal(["local-model@sha256:abc123"], models),
            () => Assert.Equal("v1/models", Assert.Single(scenario.Requests).Path));
    }

    [Fact]
    public async Task CompleteAsync_WhenSent_ShouldCallTheEngineWithTheModelAliasAndNoCredential_AC3_5()
    {
        var scenario = _fixture.Adapter().Replying(200, """{"choices":[{"message":{"content":"Done."}}]}""");

        await scenario.CompleteAsync();
        var request = Assert.Single(scenario.Requests);

        Assert.Multiple(
            () => Assert.Equal("v1/chat/completions", request.Path),
            () => Assert.Contains(LocalAiReplayFixture.Alias, request.Body, StringComparison.Ordinal),
            () => Assert.False(request.Headers.ContainsKey("Authorization")),
            () => Assert.False(request.Headers.ContainsKey("x-api-key")));
    }

    [Fact]
    public async Task CompleteAsync_WhenAnswerHasAThinkingBlock_ShouldStripItFromTheText_AC3_5()
    {
        var scenario = _fixture.Adapter().Replying(200, """{"choices":[{"message":{"content":"<think>private reasoning</think>Visible answer"}}]}""");

        var response = await scenario.CompleteAsync();
        var text = Assert.IsType<AiTextPart>(Assert.Single(response.Parts)).Text;

        Assert.Multiple(
            () => Assert.Equal("Visible answer", text),
            () => Assert.DoesNotContain("private reasoning", text, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteAsync_WhenEngineCallsAFunction_ShouldReturnTheToolCall_AC3_5()
    {
        var scenario = _fixture.Adapter().Replying(200,
            """{"choices":[{"message":{"content":"","tool_calls":[{"id":"call_7","type":"function","function":{"name":"list_items","arguments":"{\"label\":\"x\"}"}}]}}]}""");

        var response = await scenario.CompleteAsync(withTool: true);
        var call = Assert.IsType<AiToolCallPart>(Assert.Single(response.Parts));

        Assert.Multiple(
            () => Assert.Equal("call_7", call.Id),
            () => Assert.Equal("list_items", call.Name),
            () => Assert.Contains("\"label\"", call.ArgumentsJson, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteAsync_WhenAnswerStopsAtTheLength_ShouldMarkTheResponseTruncated_AC3_5()
    {
        var scenario = _fixture.Adapter().Replying(200, """{"choices":[{"finish_reason":"length","message":{"content":"Partial"}}]}""");

        var response = await scenario.CompleteAsync();

        Assert.True(response.Truncated);
    }

    [Fact]
    public async Task CompleteAsync_WhenAUserKeyIsGiven_ShouldRefuse_AC3_5()
    {
        var scenario = _fixture.Adapter();

        await Assert.ThrowsAsync<ArgumentException>(() => scenario.CompleteAsync(apiKey: "sk-user-key"));
    }
}
