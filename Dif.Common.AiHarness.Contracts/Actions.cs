namespace Dif.Common.AiHarness.Contracts;

/// <summary>
/// An AI action with its real state. <see cref="Status"/> is an action status name. <see cref="Lines"/> and <see cref="Consequences"/> come from
/// the application snapshot, never from the model text. <see cref="ReasonCode"/> is a stable code such as <c>user_declined</c> or <c>expired</c>.
/// </summary>
public sealed record AiActionResponse(
    Guid Id,
    Guid ConversationId,
    string Capability,
    string EffectLevel,
    string PolicyDecision,
    string Status,
    string? ReasonCode,
    string? ResultSummary,
    IReadOnlyList<Guid> TargetIds,
    IReadOnlyList<AiConfirmationLineDto> Lines,
    IReadOnlyList<string> Consequences,
    bool RequiresAttestation,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<AiReviewItemDto>? Findings = null,
    IReadOnlyList<AiReviewCheckDto>? Checks = null,
    Guid? TargetRefId = null);

/// <summary>One audited AI action for the tenant administrator. Never contains a key, a credential or a full tool result.</summary>
public sealed record AiActionAuditResponse(
    Guid Id,
    Guid UserId,
    Guid ConversationId,
    string Provider,
    string ModelId,
    string Capability,
    string EffectLevel,
    string PolicyDecision,
    string Status,
    string? ReasonCode,
    string ArgsSummary,
    string? ResultSummary,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    string AccessMode = AiNames.AccessModes.ApiKey,
    string? DeclaredClientName = null,
    IReadOnlyList<AiReviewItemDto>? Findings = null);

/// <summary>One labelled line of the confirmation summary (object, amount, period, ...).</summary>
public sealed record AiConfirmationLineDto(string Label, string Value);

/// <summary>An AI action of the current member awaiting confirmation. <see cref="TargetRefId"/> links it to the host object it targets.</summary>
public sealed record PendingAiActionDto(
    Guid Id,
    string Capability,
    Guid? TargetRefId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    IReadOnlyList<AiReviewItemDto> Findings,
    IReadOnlyList<AiReviewCheckDto> Checks);

/// <summary>Pending AI actions of the current member. <see cref="Count"/> is exact; <see cref="Items"/> holds at most 200 entries.</summary>
public sealed record PendingAiActionsResponse(int Count, IReadOnlyList<PendingAiActionDto> Items);

/// <summary>
/// The human decision on a pending action. <see cref="AttestAccuracy"/> is the human attestation of a transmission: it is never supplied by
/// the model and is required to be true for a transmission.
/// </summary>
public sealed record DecideAiActionRequest(bool Approve, bool AttestAccuracy)
{
    /// <summary>The attestation is not printed.</summary>
    public override string ToString() => $"DecideAiActionRequest {{ Approve = {Approve}, AttestAccuracy = <redacted> }}";
}
