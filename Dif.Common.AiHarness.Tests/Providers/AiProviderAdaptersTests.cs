using Dif.Common.AiHarness.Application.Providers;

namespace Dif.Common.AiHarness.Tests.Providers;

/// <summary>The model filters, the simulated adapter and the endpoint validation of the built-in providers.</summary>
public sealed class AiProviderAdaptersTests
{
    [Fact]
    public void OpenAiFilterKeepsChatModelsAndDropsSpecialisedOnes()
    {
        Assert.Multiple(
            () => Assert.True(AiProvidersFixture.OpenAiKeeps("gpt-4.1")),
            () => Assert.False(AiProvidersFixture.OpenAiKeeps("text-embedding-3-small")),
            () => Assert.False(AiProvidersFixture.OpenAiKeeps("whisper-1")),
            () => Assert.False(AiProvidersFixture.OpenAiKeeps(" ")));
    }

    [Fact]
    public void GeminiFilterKeepsConversationModelsAndDropsSpeechAndEmbeddings()
    {
        Assert.Multiple(
            () => Assert.True(AiProvidersFixture.GeminiKeeps("gemini-2.5-flash")),
            () => Assert.False(AiProvidersFixture.GeminiKeeps("gemini-2.5-flash-preview-tts")),
            () => Assert.False(AiProvidersFixture.GeminiKeeps("text-embedding-004")));
    }

    [Fact]
    public async Task SimulatedProviderAnswersWithTextWhenNoProbeIsDeclared()
    {
        var response = await AiProvidersFixture.SimulatedCompletion(apiKey: null, withPingTool: false);

        Assert.Multiple(
            () => Assert.False(string.IsNullOrWhiteSpace(response.Text)),
            () => Assert.Empty(response.ToolCalls));
    }

    [Fact]
    public async Task SimulatedProviderCallsThePingToolWhenDeclared()
    {
        var response = await AiProvidersFixture.SimulatedCompletion(apiKey: null, withPingTool: true);

        Assert.Multiple(
            () => Assert.Single(response.ToolCalls),
            () => Assert.Equal("ping", response.ToolCalls[0].Name));
    }

    [Theory]
    [InlineData("bad-key", AiProviderErrorKind.Auth)]
    [InlineData("rate-key", AiProviderErrorKind.RateLimited)]
    [InlineData("timeout-key", AiProviderErrorKind.Timeout)]
    [InlineData("down-key", AiProviderErrorKind.Overloaded)]
    public async Task SimulatedProviderSimulatesTheOutcomeOfAKeyPrefix(string apiKey, AiProviderErrorKind expected)
    {
        var kind = await AiProvidersFixture.SimulatedFailureKind(apiKey);

        Assert.Equal(expected, kind);
    }

    [Fact]
    public void EndpointValidatorRefusesPlainHttpOnlyInProduction()
    {
        Assert.Multiple(
            () => Assert.Empty(AiProvidersFixture.EndpointProblems(production: false, "http://localhost:8080")),
            () => Assert.Single(AiProvidersFixture.EndpointProblems(production: true, "http://api.example.com")),
            () => Assert.Empty(AiProvidersFixture.EndpointProblems(production: true, "https://api.example.com")));
    }
}
