namespace Dif.Common.AiHarness.Domain.Enums;

/// <summary>Lifecycle of one AI action. Transitions are enforced by <c>AiActionRecord</c>.</summary>
public enum AiActionStatus
{
    Proposed,
    AwaitingConfirmation,
    Refused,
    Running,
    Succeeded,
    Failed,
    NeedsVerification,
}
