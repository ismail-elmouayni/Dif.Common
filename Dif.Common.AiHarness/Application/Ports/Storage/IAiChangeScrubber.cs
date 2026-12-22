namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// Drops the unsaved changes of a wrapped capability that failed or threw, so that the turn's later save persists only the AI records. The AI
/// aggregates and their audit rows stay tracked. Implemented by the host persistence layer, which owns the change tracker; a no-op in memory.
/// </summary>
public interface IAiChangeScrubber
{
    /// <summary>Detaches every tracked entry that is not an AI aggregate or an AI audit row.</summary>
    void DetachNonAiEntries();
}
