using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Local;

/// <summary>
/// The pure mapping of one probe observation to the state shown to members. <see cref="AiNames.LocalStates.Ready"/> needs a completion that
/// succeeded: a started service with a model that is not ready is never reported as ready.
/// </summary>
public static class LocalAiStatusClassifier
{
    public static string Classify(LocalAiProbeObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (observation.Reachability != LocalAiReachability.Reachable)
        {
            return AiNames.LocalStates.InferenceError;
        }

        if (observation.Loading)
        {
            return AiNames.LocalStates.Loading;
        }

        if (!observation.ModelListed)
        {
            return AiNames.LocalStates.ModelMissing;
        }

        if (!observation.AliasMatches)
        {
            return AiNames.LocalStates.Incompatible;
        }

        return observation.ReadyCheck switch
        {
            LocalAiReadyCheck.Succeeded => AiNames.LocalStates.Ready,
            LocalAiReadyCheck.MemoryError => AiNames.LocalStates.InsufficientResources,
            LocalAiReadyCheck.NoSlot => AiNames.LocalStates.Busy,
            _ => AiNames.LocalStates.InferenceError,
        };
    }
}
