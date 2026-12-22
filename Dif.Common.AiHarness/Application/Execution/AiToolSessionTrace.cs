namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>The observable steps of one tool session. It holds names, statuses and durations only, never arguments, results or credentials.</summary>
public sealed class AiToolSessionTrace
{
    private readonly List<AiToolCallTrace> _calls = [];

    public bool Initialized { get; private set; }

    public int? ToolsListed { get; private set; }

    public IReadOnlyList<AiToolCallTrace> Calls => _calls;

    public void MarkInitialized() => Initialized = true;

    public void MarkToolsListed(int count) => ToolsListed = count;

    public void RecordCall(string name, string status, TimeSpan duration) =>
        _calls.Add(new AiToolCallTrace(name, status, (long)duration.TotalMilliseconds));
}

/// <summary>One call of the session: the capability name, its result status and its duration in milliseconds.</summary>
public sealed record AiToolCallTrace(string Name, string Status, long DurationMs);
