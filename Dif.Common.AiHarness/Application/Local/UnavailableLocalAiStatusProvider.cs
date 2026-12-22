using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Application.Local;

/// <summary>
/// Default observation until the local harness registers its probe: the service is reported as unreachable, so the assistant is never offered as ready
/// by accident.
/// </summary>
public sealed class UnavailableLocalAiStatusProvider(TimeProvider timeProvider) : ILocalAiStatusProvider
{
    public Task<LocalAiObservation> GetStatusAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new LocalAiObservation(
            AiNames.LocalStates.InferenceError,
            ServiceReachable: false,
            ModelReady: false,
            ModelId: null,
            ModelVersion: null,
            Quantization: null,
            Engine: null,
            Provisional: false,
            CheckedAt: timeProvider.GetUtcNow(),
            Message: "The local assistant service is not reachable."));
    }
}
