using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Local;

namespace Dif.Common.AiHarness.Tests.Local;

/// <summary>Owns the local harness scenarios: the probe classification, the host rules of the endpoint and the model options.</summary>
public sealed class AiLocalFixture
{
    public static string Classify(LocalAiReachability reachability, bool loading, bool listed, bool aliasMatches, LocalAiReadyCheck check) =>
        LocalAiStatusClassifier.Classify(new LocalAiProbeObservation(reachability, loading, listed, aliasMatches, check));

    public static IReadOnlyList<string> EngineProblems(bool enabled, string endpoint, string credential) =>
        LocalAiEngineOptionsValidator.Validate(new LocalAiEngineOptions { Enabled = enabled, Endpoint = endpoint, ServiceCredential = credential });

    public static IReadOnlyList<string> ModelProblems(bool enabled, bool evaluationMode) =>
        LocalAiModelOptionsValidator.Validate(new LocalAiModelOptions { Enabled = enabled, EvaluationMode = evaluationMode, Model = new LocalAiModelSettings { Id = "model", Quantization = "Q4" } });
}
