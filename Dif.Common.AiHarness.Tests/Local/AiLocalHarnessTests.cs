using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Local;

namespace Dif.Common.AiHarness.Tests.Local;

/// <summary>The status classification of the local engine, and the startup rules of its endpoint and model options.</summary>
public sealed class AiLocalHarnessTests
{
    [Fact]
    public void ClassifierReadsReadyOnlyAfterASucceededCompletion()
    {
        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Ready, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, true, true, LocalAiReadyCheck.Succeeded)),
            () => Assert.Equal(AiNames.LocalStates.InferenceError, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, true, true, LocalAiReadyCheck.Failed)),
            () => Assert.Equal(AiNames.LocalStates.InferenceError, AiLocalFixture.Classify(LocalAiReachability.Unreachable, false, false, false, LocalAiReadyCheck.NotRun)));
    }

    [Fact]
    public void ClassifierMapsLoadingMissingIncompatibleMemoryAndBusyStates()
    {
        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.Loading, AiLocalFixture.Classify(LocalAiReachability.Reachable, true, false, false, LocalAiReadyCheck.NotRun)),
            () => Assert.Equal(AiNames.LocalStates.ModelMissing, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, false, false, LocalAiReadyCheck.NotRun)),
            () => Assert.Equal(AiNames.LocalStates.Incompatible, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, true, false, LocalAiReadyCheck.NotRun)),
            () => Assert.Equal(AiNames.LocalStates.InsufficientResources, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, true, true, LocalAiReadyCheck.MemoryError)),
            () => Assert.Equal(AiNames.LocalStates.Busy, AiLocalFixture.Classify(LocalAiReachability.Reachable, false, true, true, LocalAiReadyCheck.NoSlot)));
    }

    [Fact]
    public void CleartextHttpIsAcceptedOnlyTowardsInternalHosts()
    {
        Assert.Multiple(
            () => Assert.True(LocalAiEngineOptionsValidator.IsInternalHost("localhost")),
            () => Assert.True(LocalAiEngineOptionsValidator.IsInternalHost("10.1.2.3")),
            () => Assert.True(LocalAiEngineOptionsValidator.IsInternalHost("local-ai")),
            () => Assert.True(LocalAiEngineOptionsValidator.IsInternalHost("engine.internal")),
            () => Assert.False(LocalAiEngineOptionsValidator.IsInternalHost("api.example.com")),
            () => Assert.False(LocalAiEngineOptionsValidator.IsInternalHost("8.8.8.8")));
    }

    [Fact]
    public void EngineOptionsAreCheckedOnlyWhenEnabled()
    {
        Assert.Multiple(
            () => Assert.Empty(AiLocalFixture.EngineProblems(enabled: false, endpoint: string.Empty, credential: string.Empty)),
            () => Assert.Equal(2, AiLocalFixture.EngineProblems(enabled: true, endpoint: "http://api.example.com", credential: string.Empty).Count),
            () => Assert.Empty(AiLocalFixture.EngineProblems(enabled: true, endpoint: "https://engine.example.com", credential: "secret")));
    }

    [Fact]
    public void ModelOptionsNeedAPinnedModelUnlessEvaluationModeIsOn()
    {
        Assert.Multiple(
            () => Assert.Single(AiLocalFixture.ModelProblems(enabled: true, evaluationMode: false)),
            () => Assert.Empty(AiLocalFixture.ModelProblems(enabled: true, evaluationMode: true)),
            () => Assert.Empty(AiLocalFixture.ModelProblems(enabled: false, evaluationMode: false)));
    }
}
