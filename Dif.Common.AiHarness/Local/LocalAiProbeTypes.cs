namespace Dif.Common.AiHarness.Local;

/// <summary>How the engine answered the reachability request: an answer, no answer, a refused credential, or an unexpected status.</summary>
public enum LocalAiReachability
{
    Reachable,
    Unreachable,
    Unauthorized,
    Failed,
}

/// <summary>The outcome of the one-token completion that proves the model answers. <see cref="NotRun"/> is never ready.</summary>
public enum LocalAiReadyCheck
{
    NotRun,
    Succeeded,
    MemoryError,
    NoSlot,
    Failed,
}

/// <summary>One observation of the engine, as the probe read it. It carries no credential and no endpoint.</summary>
public sealed record LocalAiProbeObservation(
    LocalAiReachability Reachability,
    bool Loading,
    bool ModelListed,
    bool AliasMatches,
    LocalAiReadyCheck ReadyCheck);
