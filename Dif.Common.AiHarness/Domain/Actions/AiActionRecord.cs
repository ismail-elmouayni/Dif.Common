using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Actions;

/// <summary>
/// One action the assistant requested (aggregate root). It is both the audit row and the confirmation record.
/// Allowed transitions: Proposed to AwaitingConfirmation, Refused, or Running; AwaitingConfirmation to Refused or Running; Running to Succeeded,
/// Failed or NeedsVerification; NeedsVerification to Succeeded or Failed after a read-only check. Any other transition is an error, so a second
/// execution of the same confirmation cannot start.
/// </summary>
public sealed class AiActionRecord : ITenantScoped
{
    /// <summary>Longest client name kept on an action.</summary>
    public const int MaxDeclaredClientNameLength = 100;

    private readonly List<Guid> _targetObjectIds = [];

    public Guid Id { get; private set; }

    public Guid ConversationId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public AiProviderId Provider { get; private set; }

    public string ModelId { get; private set; } = string.Empty;

    public string Capability { get; private set; } = string.Empty;

    public AiEffectLevel EffectLevel { get; private set; }

    /// <summary>The canonical arguments as the model supplied them (validated against the schema). Holds business data, never a key.</summary>
    public string ArgumentsJson { get; private set; } = string.Empty;

    public string ArgsSummary { get; private set; } = string.Empty;

    public string ArgsHash { get; private set; } = string.Empty;

    /// <summary>Hash of the arguments and of the state shown in the confirmation. A later change of that state refuses the action.</summary>
    public string? TargetStateHash { get; private set; }

    /// <summary>The labelled summary shown to the human for confirmation, as JSON.</summary>
    public string? ConfirmationSummaryJson { get; private set; }

    public Guid IdempotencyKey { get; private set; }

    public AiPolicyDecision PolicyDecision { get; private set; }

    /// <summary>The client name an external MCP client declared, bounded and not verified. Null for the API-key and local modes.</summary>
    public string? DeclaredClientName { get; private set; }

    /// <summary>How the action was authorised, derived from the provider. Not stored on its own.</summary>
    public AiAccessMode AccessMode => Provider == AiProviderId.ExternalMcp ? AiAccessMode.Mcp : AiAccessMode.ApiKey;

    public AiActionStatus Status { get; private set; }

    public string? ReasonCode { get; private set; }

    public string? ResultSummary { get; private set; }

    public IReadOnlyList<Guid> TargetObjectIds => _targetObjectIds;

    /// <summary>The review report fixed at confirmation, as JSON. Null when the host attached no review.</summary>
    public string? ReviewJson { get; private set; }

    /// <summary>The host object the action targets, when its capability targets one. Opaque to the package.</summary>
    public Guid? TargetRefId { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    // Parameterless constructor reserved for persistence materialization; use Propose.
    private AiActionRecord()
    {
    }

    /// <summary>Creates the record of a requested action in the Proposed state.</summary>
    public static AiActionRecord Propose(
        Guid id,
        Guid conversationId,
        Guid userId,
        Guid tenantId,
        AiProviderId provider,
        string modelId,
        string capability,
        AiEffectLevel effectLevel,
        string argumentsJson,
        string argsSummary,
        string argsHash,
        AiPolicyDecision policyDecision,
        Guid idempotencyKey,
        DateTimeOffset now,
        string? declaredClientName = null) =>
        new()
        {
            Id = id,
            ConversationId = conversationId,
            UserId = userId,
            TenantId = tenantId,
            Provider = provider,
            ModelId = modelId,
            Capability = capability,
            EffectLevel = effectLevel,
            ArgumentsJson = argumentsJson,
            ArgsSummary = argsSummary,
            ArgsHash = argsHash,
            PolicyDecision = policyDecision,
            IdempotencyKey = idempotencyKey,
            Status = AiActionStatus.Proposed,
            CreatedAt = now,
            DeclaredClientName = BoundClientName(declaredClientName),
        };

    public bool IsExpired(DateTimeOffset now) => ExpiresAt is { } expiry && now > expiry;

    /// <summary>Waits for the human decision, binding it to the state shown (<paramref name="targetStateHash"/>).</summary>
    /// <remarks>The review and the target are stored only here, once; a caller without a review passes neither and both stay null.</remarks>
    public Result RequestConfirmation(
        string targetStateHash,
        string confirmationSummaryJson,
        DateTimeOffset expiresAt,
        string? reviewJson = null,
        Guid? targetRefId = null)
    {
        if (Status != AiActionStatus.Proposed)
        {
            return IllegalTo(AiActionStatus.AwaitingConfirmation);
        }

        TargetStateHash = targetStateHash;
        ConfirmationSummaryJson = confirmationSummaryJson;
        ExpiresAt = expiresAt;
        ReviewJson = reviewJson;
        TargetRefId = targetRefId;
        Status = AiActionStatus.AwaitingConfirmation;
        return Result.Ok();
    }

    /// <summary>Refuses the action with a stable reason code. Nothing is executed.</summary>
    public Result RecordRefusal(string reasonCode)
    {
        if (Status is not (AiActionStatus.Proposed or AiActionStatus.AwaitingConfirmation))
        {
            return IllegalTo(AiActionStatus.Refused);
        }

        ReasonCode = reasonCode;
        Status = AiActionStatus.Refused;
        return Result.Ok();
    }

    /// <summary>
    /// Moves to Running before the execution is dispatched. An allowed action runs without confirmation; a confirmed one needs an unexpired
    /// confirmation. This single transition is what prevents a second execution.
    /// </summary>
    public Result BeginExecution(DateTimeOffset now)
    {
        if (Status == AiActionStatus.AwaitingConfirmation)
        {
            if (IsExpired(now))
            {
                return Result.Fail(AiErrors.Expired());
            }

            ConfirmedAt = now;
        }
        else if (Status != AiActionStatus.Proposed || PolicyDecision != AiPolicyDecision.Allowed)
        {
            return IllegalTo(AiActionStatus.Running);
        }

        Status = AiActionStatus.Running;
        return Result.Ok();
    }

    public Result Succeed(string resultSummary, IEnumerable<Guid> targetObjectIds)
    {
        if (Status != AiActionStatus.Running)
        {
            return IllegalTo(AiActionStatus.Succeeded);
        }

        ResultSummary = resultSummary;
        _targetObjectIds.Clear();
        _targetObjectIds.AddRange(targetObjectIds);
        Status = AiActionStatus.Succeeded;
        return Result.Ok();
    }

    public Result Fail(string reasonCode, string resultSummary)
    {
        if (Status != AiActionStatus.Running)
        {
            return IllegalTo(AiActionStatus.Failed);
        }

        ReasonCode = reasonCode;
        ResultSummary = resultSummary;
        Status = AiActionStatus.Failed;
        return Result.Ok();
    }

    /// <summary>An execution ended in doubt (timeout, lost response). It is never retried automatically; a read-only check decides.</summary>
    public Result NeedVerification(string reasonCode)
    {
        if (Status != AiActionStatus.Running)
        {
            return IllegalTo(AiActionStatus.NeedsVerification);
        }

        ReasonCode = reasonCode;
        Status = AiActionStatus.NeedsVerification;
        return Result.Ok();
    }

    /// <summary>Settles an uncertain execution after a read-only check of the real state.</summary>
    public Result ResolveVerification(bool succeeded, string resultSummary, IEnumerable<Guid> targetObjectIds)
    {
        if (Status != AiActionStatus.NeedsVerification)
        {
            return IllegalTo(succeeded ? AiActionStatus.Succeeded : AiActionStatus.Failed);
        }

        ResultSummary = resultSummary;
        _targetObjectIds.Clear();
        _targetObjectIds.AddRange(targetObjectIds);
        Status = succeeded ? AiActionStatus.Succeeded : AiActionStatus.Failed;
        return Result.Ok();
    }

    /// <summary>Trims the declared name and bounds it; a blank name is no name.</summary>
    private static string? BoundClientName(string? declaredClientName)
    {
        var trimmed = declaredClientName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxDeclaredClientNameLength ? trimmed : trimmed[..MaxDeclaredClientNameLength];
    }

    private Result IllegalTo(AiActionStatus target) =>
        Result.Fail(AiErrors.IllegalTransition(Status.ToString(), target.ToString()));
}
