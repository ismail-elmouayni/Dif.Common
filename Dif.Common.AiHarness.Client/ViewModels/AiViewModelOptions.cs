namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// Settings the host gives the ViewModels. The local provider identifier is the host's (the harness has no fixed name for it); the timings and
/// the delay exist so the polling of a running turn can be driven without real time in tests.
/// </summary>
public sealed class AiViewModelOptions
{
    /// <summary>The identifier of the local assistant provider in this host, or null when the host has none.</summary>
    public string? LocalProviderId { get; set; }

    /// <summary>How often the messages of a running turn are read again (the tool calls and confirmations the server appends).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>How often the local assistant's readiness is read again while it is not ready yet.</summary>
    public TimeSpan LocalStatusInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>The wait between two polls. Replaceable so tests run without real time.</summary>
    public Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (delay, ct) => Task.Delay(delay, ct);

    /// <summary>The clock of the relative dates (today, yesterday). Replaceable so tests run on a fixed date.</summary>
    public TimeProvider Clock { get; set; } = TimeProvider.System;
}
