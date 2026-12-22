using Dif.Common.AiHarness.Application.Ports.Storage;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>A scrubber that counts its calls, so tests can check that a failed capability detaches unsaved changes.</summary>
public sealed class RecordingAiChangeScrubber : IAiChangeScrubber
{
    public int DetachCount { get; private set; }

    public void DetachNonAiEntries() => DetachCount++;
}
