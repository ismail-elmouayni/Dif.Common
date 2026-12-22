namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>The kind of the tool an MCP call requested: read for the read effect level, write for any other registered level, other for an unknown tool.</summary>
public enum AiMcpCallKind
{
    Read,
    Write,
    Other,
}

/// <summary>
/// The closed outcome of one MCP call. <see cref="Success"/> covers a completed call and a call answered with a confirmation request; the others are
/// the failure categories, and <see cref="Unexpected"/> is a failure that is not public (a refusal outside the list, a failed tool, an exception).
/// </summary>
public enum AiMcpCallOutcome
{
    Success,
    Validation,
    NotFound,
    Forbidden,
    Unexpected,
}

/// <summary>One completed MCP call. It carries no tool name, argument, result or identity: only the kind and the outcome.</summary>
public sealed record AiMcpCallMeasurement(AiMcpCallKind Kind, AiMcpCallOutcome Outcome);

/// <summary>
/// Receives one measurement per MCP <c>tools/call</c>, including a call that throws (the exception is then rethrown unchanged). The host records it
/// with its own instruments (a Meter, for example). The default observer records nothing. A failure of the observer never changes the call.
/// </summary>
public interface IAiMcpCallObserver
{
    void CallCompleted(AiMcpCallMeasurement measurement);
}

/// <summary>The default observer: it records nothing.</summary>
public sealed class NoOpAiMcpCallObserver : IAiMcpCallObserver
{
    public void CallCompleted(AiMcpCallMeasurement measurement)
    {
    }
}
