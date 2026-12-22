using System.Diagnostics;

namespace Dif.Common.AiHarness.Application.Options;

/// <summary>
/// Telemetry of the retention iterations. Each iteration opens one root activity on <see cref="ActivitySource"/> named <see cref="ActivityName"/>, with an
/// error status when it fails (the existing log is kept). A host sets its own background source and name; with no source, no activity is opened.
/// </summary>
public sealed class AiRetentionOptions
{
    /// <summary>The activity source of the iterations, or null to open no activity.</summary>
    public ActivitySource? ActivitySource { get; set; }

    /// <summary>The name of the root activity of one iteration.</summary>
    public string ActivityName { get; set; } = "ai_harness.retention";
}
