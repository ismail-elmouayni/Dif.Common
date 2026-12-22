namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The results of the calls of one turn, in call order. The MCP server stores each <see cref="AiToolResult"/> here, because the audit action cannot
/// cross the protocol; the client reads the entry of the call it just made. Scoped to the turn (one request scope).
/// </summary>
public sealed class AiToolResultLedger
{
    private readonly List<AiToolResult> _results = [];

    /// <summary>Number of calls already executed in the turn: the value the executor takes as <c>CallsBeforeThisOne</c>.</summary>
    public int Count => _results.Count;

    public AiToolResult? Last => _results.Count == 0 ? null : _results[^1];

    public void Add(AiToolResult result) => _results.Add(result ?? throw new ArgumentNullException(nameof(result)));
}
