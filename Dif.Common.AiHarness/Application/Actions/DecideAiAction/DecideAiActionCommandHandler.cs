using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Chat;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions.DecideAiAction;

/// <summary>
/// Executes a confirmed action. The access is re-checked, the state the human saw is recomputed and must match the bound hash, the action moves to
/// Running in a saved step before anything is dispatched, and the outcome is recorded with its audit row. A decision on an action that is no longer
/// awaiting confirmation, or that another request has just moved on, returns its current state and runs nothing.
/// </summary>
public sealed class DecideAiActionCommandHandler(
    IAiHostContext host,
    IAiActionStore actions,
    AiToolExecutor executor,
    AiCapabilityRegistry registry,
    IAiReviewer reviewer,
    IMediator mediator,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<DecideAiActionCommand, AiActionResponse>
{
    private const string _defaultResultSummary = "Completed.";

    public async Task<Result<AiActionResponse>> HandleAsync(DecideAiActionCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.TenantNotFound(command.TenantId));
        }

        var rights = await host.GetRightsAsync(cancellationToken);
        if (rights.IsImpersonating)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.Conflict(AiChatNotices.ImpersonationRefused));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var action = await actions.FindAsync(command.ActionId, userId, command.TenantId, cancellationToken);
        if (action is null)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.ActionNotFound(command.ActionId));
        }

        if (action.Status != AiActionStatus.AwaitingConfirmation)
        {
            return Result.Ok(AiActionMapping.ToResponse(action));
        }

        var now = clock.GetUtcNow();
        if (!command.Approve)
        {
            return await RefuseAsync(action, "user_declined");
        }

        if (action.IsExpired(now))
        {
            return await RefuseAsync(action, "expired");
        }

        var access = await executor.RecheckAccessAsync(action, cancellationToken);
        if (access.Decision == AiPolicyDecision.Forbidden)
        {
            return await RefuseAsync(action, access.ReasonCode ?? "forbidden");
        }

        if (!registry.TryGet(action.Capability, out var capability))
        {
            return await RefuseAsync(action, "unknown_capability");
        }

        if (capability.Level == AiEffectLevel.Transmit && !command.AttestAccuracy)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.Invalid(AiServerTexts.Get("Action.AttestationRequired"), nameof(command.AttestAccuracy)));
        }

        var call = new AiCapabilityCall(
            command.TenantId,
            JsonNode.Parse(action.ArgumentsJson) ?? new JsonObject(),
            mediator,
            AttestAccuracy: false,
            Since: action.ConfirmedAt,
            Now: now,
            cancellationToken);

        var stateJson = "null";
        IReadOnlyList<Guid> targets = [];
        if (capability.SnapshotAsync is not null)
        {
            var taken = await capability.SnapshotAsync(call);
            if (taken.IsFailed)
            {
                return await RefuseAsync(action, "target_not_found");
            }

            stateJson = AiCanonicalJson.Canonicalize(taken.Value.State);
            targets = taken.Value.TargetIds;
        }

        // The formula the confirmation used: the arguments hash and the canonical state, plus the reviewer's fingerprint only when the confirmation bound
        // one. A confirmation that bound none (no review, or inputs unreadable then) is compared on the state alone and the reviewer is not asked.
        var inputsBound = capability.ChecksReview && AiActionMapping.BoundFingerprint(action.ReviewJson) is not null;
        string? currentFingerprint = null;
        if (inputsBound)
        {
            var reading = await reviewer.FingerprintAsync(new AiReviewRequest(command.TenantId, action.UserId, capability.Name, action.ArgumentsJson, null), cancellationToken);
            if (reading is AiFingerprintReading.Unavailable)
            {
                // A failed read is not a change of the data: nothing is refused or executed, and the human can decide again (spec 37, AC-5.b).
                return Result.Fail<AiActionResponse>(AiActionAccess.Unavailable(AiServerTexts.Get("Action.InputsUnavailable")));
            }

            currentFingerprint = reading is AiFingerprintReading.Fingerprint readable ? readable.Value : null;
        }

        var stateInput = $"{action.ArgsHash}\n{stateJson}";
        var currentHash = AiContentHash.Sha256Hex(currentFingerprint is null ? stateInput : $"{stateInput}\n{currentFingerprint}");
        if (currentHash != action.TargetStateHash)
        {
            return await RefuseAsync(action, "data_changed");
        }

        var began = action.BeginExecution(now);
        if (began.IsFailed)
        {
            // Another confirmation moved the action on after this request loaded it: that outcome is the answer.
            return await ReplayAsync(action);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (AiConcurrentChangeException)
        {
            // Another confirmation of the same action won the race and is already running or done.
            return await ReplayAsync(action);
        }

        // The write runs to completion: the request's cancellation does not interrupt it. Its outcome is saved with no token either.
        var writeCall = call with { AttestAccuracy = command.AttestAccuracy, CancellationToken = CancellationToken.None };
        await ExecuteAndRecordAsync(action, capability, writeCall, targets);
        return Result.Ok(AiActionMapping.ToResponse(action));
    }

    /// <summary>
    /// Runs the wrapped command. A failure result is a failure. A timeout or an unexpected exception leaves the outcome unknown, so the action goes to
    /// NeedsVerification and is never retried automatically.
    /// </summary>
    private async Task ExecuteAndRecordAsync(AiActionRecord action, AiCapability capability, AiCapabilityCall call, IReadOnlyList<Guid> targets)
    {
        Result<object> result;
        try
        {
            result = await executor.RunCapabilityAsync(capability, call);
        }
        catch (AiArgumentException)
        {
            action.Fail("invalid_arguments", AiServerTexts.Get("Action.ArgumentsNoLongerValid"));
            await RecordOutcomeAsync(action);
            return;
        }
        catch (OperationCanceledException)
        {
            action.NeedVerification("timeout");
            await RecordOutcomeAsync(action);
            return;
        }
        catch (Exception)
        {
            action.NeedVerification("execution_uncertain");
            await RecordOutcomeAsync(action);
            return;
        }

        if (result.IsFailed)
        {
            action.Fail("execution_failed", string.Join(" ", result.Errors.Select(error => error.Message)));
        }
        else
        {
            action.Succeed(capability.SummarizeResult?.Invoke(result.Value) ?? _defaultResultSummary, targets);
        }

        await RecordOutcomeAsync(action);
    }

    private async Task RecordOutcomeAsync(AiActionRecord action)
    {
        executor.Audit(action);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<Result<AiActionResponse>> RefuseAsync(AiActionRecord action, string reason)
    {
        action.RecordRefusal(reason);
        executor.Audit(action);
        try
        {
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }
        catch (AiConcurrentChangeException)
        {
            // A confirmation or another decision saved the action first: its state is the answer, and nothing is refused twice.
            return await ReplayAsync(action);
        }

        return Result.Ok(AiActionMapping.ToResponse(action));
    }

    /// <summary>Answers with the stored state of the action after a lost race. Nothing is executed and nothing is audited again.</summary>
    private async Task<Result<AiActionResponse>> ReplayAsync(AiActionRecord action)
    {
        var current = await actions.FindAsync(action.Id, action.UserId, action.TenantId, CancellationToken.None);
        return Result.Ok(AiActionMapping.ToResponse(current ?? action));
    }
}
