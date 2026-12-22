using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Providers;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The Gemini adapter: generateContent on the model path with the Google key header, synthesized call ids, and the generation-model filter.</summary>
public sealed class GeminiProviderAdapterTests
{
    private readonly ProviderReplayFixture _fixture = new();

    [Fact]
    public async Task CompleteAsync_WhenModelCallsAFunction_ShouldReturnTheCallWithAnId_AC3_3()
    {
        var response = await _fixture.Gemini()
            .Replying(200, """{"candidates":[{"content":{"parts":[{"functionCall":{"name":"list_items","args":{"label":"x"}}}]}}],"usageMetadata":{"promptTokenCount":4,"candidatesTokenCount":1}}""")
            .CompleteAsync();

        var call = Assert.IsType<AiToolCallPart>(Assert.Single(response.Parts));
        Assert.Multiple(
            () => Assert.Equal("list_items", call.Name),
            () => Assert.False(string.IsNullOrWhiteSpace(call.Id)),
            () => Assert.Equal(4, response.Usage.InputTokens));
    }

    [Fact]
    public async Task CompleteAsync_WhenSent_ShouldPostToTheModelPathWithTheGoogleKeyHeader_AC3_2()
    {
        var scenario = _fixture.Gemini().Replying(200, """{"candidates":[{"content":{"parts":[{"text":"Done."}]}}],"usageMetadata":{"promptTokenCount":1,"candidatesTokenCount":1}}""");

        await scenario.CompleteAsync("gemini-2.5-flash");
        var request = Assert.Single(scenario.Requests);

        Assert.Multiple(
            () => Assert.Equal("v1beta/models/gemini-2.5-flash:generateContent", request.Path),
            () => Assert.Equal(ProviderReplayFixture.ApiKey, request.Headers["x-goog-api-key"]),
            () => Assert.DoesNotContain(ProviderReplayFixture.ApiKey, request.Body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListModelsAsync_WhenProviderListsEmbeddingModels_ShouldKeepTheGenerationModelsOnly_AC3_3()
    {
        var scenario = _fixture.Gemini().Replying(200,
            """{"models":[{"name":"models/gemini-2.5-flash","supportedGenerationMethods":["generateContent"]},{"name":"models/text-embedding-004","supportedGenerationMethods":["embedContent"]}]}""");

        var models = await scenario.ListModelsAsync();

        Assert.Multiple(
            () => Assert.Equal(["gemini-2.5-flash"], models),
            () => Assert.StartsWith("v1beta/models", Assert.Single(scenario.Requests).Path, StringComparison.Ordinal));
    }
}
