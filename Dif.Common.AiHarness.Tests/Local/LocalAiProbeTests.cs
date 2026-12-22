using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Local;

/// <summary>The local status probe: it reads the engine's health, model list and one-token check, derives the state, and caches it.</summary>
public sealed class LocalAiProbeTests
{
    private readonly LocalAiReplayFixture _fixture = new();

    [Fact]
    public async Task GetStatusAsync_WhenEngineAnswersAndTheModelIsListed_ShouldReportReady_AC3_5()
    {
        var status = await _fixture.Probe()
            .HealthReplies(200)
            .ModelsListed(LocalAiReplayFixture.Alias)
            .ReadyCheckReplies(200, """{"choices":[{"message":{"content":"ok"}}]}""")
            .GetStatusAsync();

        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Ready, status.State),
            () => Assert.True(status.ServiceReachable),
            () => Assert.True(status.ModelReady));
    }

    [Fact]
    public async Task GetStatusAsync_WhenEngineIsLoading_ShouldReportLoadingWithoutListingModels_AC3_5()
    {
        var scenario = _fixture.Probe().HealthReplies(503);

        var status = await scenario.GetStatusAsync();

        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Loading, status.State),
            () => Assert.Single(scenario.Requests));
    }

    [Fact]
    public async Task GetStatusAsync_WhenTheModelIsNotListed_ShouldReportModelMissing_AC3_5()
    {
        var status = await _fixture.Probe()
            .HealthReplies(200)
            .ModelsListed("another-model")
            .GetStatusAsync();

        Assert.Equal(AiNames.LocalStates.ModelMissing, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_WhenTheCheckRunsOutOfMemory_ShouldReportInsufficientResources_AC3_5()
    {
        var status = await _fixture.Probe()
            .HealthReplies(200)
            .ModelsListed(LocalAiReplayFixture.Alias)
            .ReadyCheckReplies(500, """{"error":"out of memory while loading the model"}""")
            .GetStatusAsync();

        Assert.Equal(AiNames.LocalStates.InsufficientResources, status.State);
    }

    [Fact]
    public async Task GetStatusAsync_WhenCalledAgainWithinTheCacheWindow_ShouldNotProbeTheEngineAgain_AC3_5()
    {
        var scenario = _fixture.Probe()
            .HealthReplies(200)
            .ModelsListed(LocalAiReplayFixture.Alias)
            .ReadyCheckReplies(200, """{"choices":[{"message":{"content":"ok"}}]}""");
        await scenario.GetStatusAsync();
        var requestsAfterFirst = scenario.Requests.Count;

        var second = await scenario.GetStatusAsync();

        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Ready, second.State),
            () => Assert.Equal(requestsAfterFirst, scenario.Requests.Count));
    }

    [Fact]
    public async Task GetStatusAsync_WhenATurnHoldsTheSlot_ShouldReportBusyWithoutProbing_AC3_5()
    {
        var scenario = _fixture.Probe().TurnRunning();

        var status = await scenario.GetStatusAsync();

        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Busy, status.State),
            () => Assert.Empty(scenario.Requests));
    }
}
