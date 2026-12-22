namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>Real state found by a read-only check after an uncertain execution.</summary>
public enum AiVerificationState
{
    Succeeded,
    InProgress,
    NotDone,
}
