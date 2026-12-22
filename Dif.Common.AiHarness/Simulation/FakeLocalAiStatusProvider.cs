using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Local;

namespace Dif.Common.AiHarness.Simulation;

/// <summary>
/// The local status for tests and the development environment when the simulation is enabled: no engine is contacted. The state is settable, and it
/// is ready by default so the simulated local provider can answer.
/// </summary>
public sealed class FakeLocalAiStatusProvider(
    LocalAiModelOptions options,
    LocalAiEngineOptions engine,
    TimeProvider clock) : ILocalAiStatusProvider
{
    private volatile string _state = AiNames.LocalStates.Ready;

    public string State => _state;

    public void Set(string state) => _state = state;

    public Task<LocalAiObservation> GetStatusAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var state = _state;
        return Task.FromResult(new LocalAiObservation(
            state,
            ServiceReachable: state != AiNames.LocalStates.InferenceError,
            ModelReady: state == AiNames.LocalStates.Ready,
            ModelId: options.Model.Id,
            ModelVersion: options.Model.Revision,
            Quantization: options.Model.Quantization,
            Engine: engine.Engine,
            Provisional: options.Selection != LocalAiSelection.Validated,
            CheckedAt: clock.GetUtcNow(),
            Message: AiServerTexts.Get($"Local.{state}")));
    }
}
