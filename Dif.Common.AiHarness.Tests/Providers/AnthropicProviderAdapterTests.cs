using System.Net;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The Anthropic adapter: the request it builds, the answer it parses, the errors it maps, and the key it never echoes.</summary>
public sealed class AnthropicProviderAdapterTests
{
    private readonly ProviderReplayFixture _fixture = new();

    [Fact]
    public async Task CompleteAsync_WhenModelAsksForATool_ShouldReturnTheToolCallAndTheUsage_AC3_3()
    {
        var response = await _fixture.Anthropic()
            .Replying(200, """{"content":[{"type":"tool_use","id":"tu_1","name":"list_items","input":{"label":"x"}}],"usage":{"input_tokens":12,"output_tokens":3},"stop_reason":"tool_use"}""")
            .CompleteAsync();

        var call = Assert.IsType<AiToolCallPart>(Assert.Single(response.Parts));
        Assert.Multiple(
            () => Assert.Equal("tu_1", call.Id),
            () => Assert.Equal("list_items", call.Name),
            () => Assert.Contains("\"label\"", call.ArgumentsJson, StringComparison.Ordinal),
            () => Assert.Equal(12, response.Usage.InputTokens),
            () => Assert.False(response.Truncated));
    }

    [Fact]
    public async Task CompleteAsync_WhenSent_ShouldPostToTheMessagesPathWithTheKeyInItsHeaderOnly_AC3_2()
    {
        var scenario = _fixture.Anthropic().Replying(200, """{"content":[{"type":"text","text":"Done."}],"usage":{"input_tokens":1,"output_tokens":1}}""");

        var response = await scenario.CompleteAsync("claude-sonnet-5-5");
        var request = Assert.Single(scenario.Requests);

        Assert.Multiple(
            () => Assert.Equal("POST", request.Method),
            () => Assert.Equal("v1/messages", request.Path),
            () => Assert.Equal(ProviderReplayFixture.ApiKey, request.Headers["x-api-key"]),
            () => Assert.Equal(AnthropicProviderAdapter.ApiVersion, request.Headers["anthropic-version"]),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, request.Body, StringComparison.Ordinal),
            () => Assert.Contains("claude-sonnet-5-5", request.Body, StringComparison.Ordinal),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, response.Parts.OfType<AiTextPart>().Select(part => part.Text).Single(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteAsync_WhenOutputStopsAtTheLimit_ShouldMarkTheResponseTruncated_AC3_3()
    {
        var response = await _fixture.Anthropic()
            .Replying(200, """{"content":[{"type":"tool_use","id":"tu_2","name":"list_items","input":{}}],"usage":{"input_tokens":5,"output_tokens":256},"stop_reason":"max_tokens"}""")
            .CompleteAsync();

        Assert.True(response.Truncated);
    }

    [Fact]
    public async Task CompleteAsync_WhenProviderRefusesTheKey_ShouldThrowAnAuthError_AC3_2()
    {
        var scenario = _fixture.Anthropic().Replying(401, """{"error":{"message":"invalid x-api-key"}}""");

        var exception = await Assert.ThrowsAsync<AiProviderException>(() => scenario.CompleteAsync());

        Assert.Multiple(
            () => Assert.Equal(AiProviderErrorKind.Auth, exception.Kind),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, exception.Message, StringComparison.Ordinal),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, exception.Diagnostic ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteAsync_WhenRateLimited_ShouldThrowARateLimitError_AC3()
    {
        var scenario = _fixture.Anthropic().Replying((int)HttpStatusCode.TooManyRequests, """{"error":{"message":"slow down"}}""");

        var exception = await Assert.ThrowsAsync<AiProviderException>(() => scenario.CompleteAsync());

        Assert.Equal(AiProviderErrorKind.RateLimited, exception.Kind);
    }

    [Fact]
    public async Task ListModelsAsync_WhenProviderListsModels_ShouldReturnTheIdsInTheProviderOrder_AC3()
    {
        var scenario = _fixture.Anthropic().Replying(200, """{"data":[{"id":"claude-a"},{"id":"claude-b"}],"has_more":false}""");

        var models = await scenario.ListModelsAsync();
        var request = Assert.Single(scenario.Requests);

        Assert.Multiple(
            () => Assert.Equal(["claude-a", "claude-b"], models),
            () => Assert.StartsWith("v1/models", request.Path, StringComparison.Ordinal),
            () => Assert.Equal(ProviderReplayFixture.ApiKey, request.Headers["x-api-key"]));
    }
}
