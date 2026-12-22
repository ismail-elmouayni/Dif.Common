using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The OpenAI adapter: Responses API requests with a bearer key, function calls back as tool calls, and the chat-model filter on the list.</summary>
public sealed class OpenAiProviderAdapterTests
{
    private readonly ProviderReplayFixture _fixture = new();

    [Fact]
    public async Task CompleteAsync_WhenModelCallsAFunction_ShouldReturnTheFunctionCall_AC3_3()
    {
        var response = await _fixture.OpenAi()
            .Replying(200, """{"output":[{"type":"function_call","call_id":"call_9","name":"list_items","arguments":"{\"label\":\"x\"}"}],"usage":{"input_tokens":5,"output_tokens":2}}""")
            .CompleteAsync();

        var call = Assert.IsType<AiToolCallPart>(Assert.Single(response.Parts));
        Assert.Multiple(
            () => Assert.Equal("call_9", call.Id),
            () => Assert.Equal("list_items", call.Name),
            () => Assert.Equal(5, response.Usage.InputTokens));
    }

    [Fact]
    public async Task CompleteAsync_WhenSent_ShouldPostToTheResponsesPathWithTheBearerKey_AC3_2()
    {
        var scenario = _fixture.OpenAi().Replying(200, """{"output":[{"type":"message","content":[{"type":"output_text","text":"Done."}]}],"usage":{"input_tokens":1,"output_tokens":1}}""");

        await scenario.CompleteAsync("gpt-5");
        var request = Assert.Single(scenario.Requests);

        Assert.Multiple(
            () => Assert.Equal("v1/responses", request.Path),
            () => Assert.Equal($"Bearer {ProviderReplayFixture.ApiKey}", request.Headers["Authorization"]),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, request.Body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListModelsAsync_WhenProviderListsSpecialisedModels_ShouldKeepTheChatModelsOnly_AC3_3()
    {
        var scenario = _fixture.OpenAi().Replying(200, """{"data":[{"id":"gpt-5"},{"id":"text-embedding-3-small"},{"id":"whisper-1"}]}""");

        var models = await scenario.ListModelsAsync();

        Assert.Multiple(
            () => Assert.Contains("gpt-5", models),
            () => Assert.DoesNotContain("text-embedding-3-small", models),
            () => Assert.DoesNotContain("whisper-1", models));
    }

    [Fact]
    public async Task CompleteAsync_WhenProviderFails_ShouldThrowWithoutTheKey_AC3_2()
    {
        var scenario = _fixture.OpenAi().Replying(500, $"{{\"error\":\"upstream failure for {ProviderReplayFixture.ApiKey}\"}}");

        var exception = await Assert.ThrowsAsync<AiProviderException>(() => scenario.CompleteAsync());

        Assert.Multiple(
            () => Assert.Equal(AiProviderErrorKind.Overloaded, exception.Kind),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, exception.Message, StringComparison.Ordinal),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, exception.Diagnostic ?? string.Empty, StringComparison.Ordinal));
    }
}
