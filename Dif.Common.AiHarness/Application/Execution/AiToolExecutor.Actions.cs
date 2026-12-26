using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Execution;

public sealed partial class AiToolExecutor
{
    /// <summary>Refuses with a reason and an optional stable code, keeping the audit row of the refusal.</summary>
    private Task<AiToolResult> RefuseAsync(AiToolInvocation invocation, string reason, string message, string? code)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var tenantId = EstablishedTenant();
        if (tenantId is null)
        {
            return Task.FromResult(new AiToolResult("refused", Json(new { status = "refused", reason = AiRefusalReasons.TenantNotEstablished, code = AiRefusalReasons.TenantNotEstablished, retryable = false, message = "No tenant is established for this request." }), null));
        }

        var known = registry.TryGet(invocation.CapabilityName, out var capability);
        var arguments = ParseArguments(invocation.ArgumentsJson);

        // A review of a confirmation capability never enters the stored arguments, their summary or their hash.
        if (known && capability!.Level is AiEffectLevel.Validate or AiEffectLevel.Transmit && arguments is JsonObject argumentObject)
        {
            argumentObject.Remove(ModelFindingsArgument);
        }

        var canonicalArguments = AiCanonicalJson.Canonicalize(arguments);
        var action = AiActionRecord.Propose(
            Guid.NewGuid(),
            invocation.ConversationId,
            invocation.UserId,
            tenantId.Value,
            invocation.Provider,
            invocation.ModelId,
            known ? capability!.Name : "unknown_capability",
            known ? capability!.Level : AiEffectLevel.Read,
            canonicalArguments,
            known ? Summarize(arguments) : UnknownSummary(invocation.CapabilityName, arguments),
            AiContentHash.Sha256Hex(canonicalArguments),
            AiPolicyDecision.Forbidden,
            Guid.NewGuid(),
            clock.GetUtcNow(),
            invocation.DeclaredClientName);
        actions.Add(action);
        return Task.FromResult(Refuse(action, reason, message, code));
    }

    private async Task<AiToolResult> ExecuteAllowedAsync(AiActionRecord action, AiCapability capability, AiCapabilityCall call, DateTimeOffset now, int resultMaxChars)
    {
        var started = action.BeginExecution(now);
        if (started.IsFailed)
        {
            return CloseFailed(action, AiRefusalReasons.InvalidState, SafeMessage(started));
        }

        // A write runs to completion: the turn's stop and deadline apply between steps only, so it gets no request token.
        var writes = IsWrite(capability.Level);
        var runCall = writes ? call with { CancellationToken = CancellationToken.None } : call;
        Result<object> result;
        try
        {
            result = await RunCapabilityAsync(capability, runCall);
        }
        catch (AiArgumentException argument)
        {
            return CloseFailed(action, AiRefusalReasons.InvalidArguments, argument.Message);
        }
        catch (OperationCanceledException) when (writes)
        {
            return CloseUncertain(action, AiToolError.TimeoutCode);
        }
        catch (Exception) when (writes)
        {
            return CloseUncertain(action, "execution_uncertain");
        }
        catch (OperationCanceledException)
        {
            return CloseFailed(action, AiToolError.TimeoutCode, "The deadline passed during the read.");
        }
        catch (Exception) when (!writes)
        {
            return CloseFailed(action, "execution_error", "Internal error while running the tool.");
        }

        if (result.IsFailed)
        {
            return CloseFailed(action, "execution_failed", SafeMessage(result));
        }

        var content = result.Value as AiToolContent;
        var images = content?.Images ?? [];
        if (images.Count > limits.MaxImagesPerTurn || images.Any(image => image.Data.Length > limits.MaxImageBytes))
        {
            return CloseFailed(action, AiToolError.ResultTooLargeCode, $"A tool returns at most {limits.MaxImagesPerTurn} images of {limits.MaxImageBytes} bytes each.");
        }

        action.Succeed($"{capability.Name}: result obtained", []);
        Audit(action);
        var payload = JsonSerializer.SerializeToNode(content?.Value ?? result.Value, AiJson.Options);
        var oversized = AiUntrustedData.IsOversized(payload, resultMaxChars);
        var wrapped = AiUntrustedData.Wrap(untrustedDataSource, capability.Name, payload, resultMaxChars, max => AiToolError.ResultTooLarge(max).Message);
        if (!oversized && result.Value is AiWebSearchContent)
        {
            var search = JsonNode.Parse(wrapped)!.AsObject();
            search[AiWebSearchContent.EnvelopeField] = true;
            return new AiToolResult("completed", search.ToJsonString(), action);
        }

        if (oversized || images.Count == 0)
        {
            return new AiToolResult(oversized ? "failed" : "completed", wrapped, action);
        }

        // Only the count is stored: the images travel beside the envelope, for this turn.
        var envelope = JsonNode.Parse(wrapped)!.AsObject();
        envelope[AiToolContent.CountField] = images.Count;
        return new AiToolResult("completed", envelope.ToJsonString(), action) { Images = images };
    }

    /// <summary>
    /// Fixes the confirmation: the snapshot, the review (the host review of the state, merged with the model findings) and the target hash. The review
    /// fingerprint joins the hash only for the capabilities that run a review, so the other confirmations keep the original hash formula.
    /// </summary>
    private async Task<AiToolResult> RequestConfirmationAsync(
        AiActionRecord action,
        AiCapability capability,
        AiCapabilityCall call,
        DateTimeOffset now,
        JsonNode? modelFindings,
        int? modelFindingsBytes)
    {
        AiTargetSnapshot snapshot;
        if (capability.SnapshotAsync is null)
        {
            snapshot = new AiTargetSnapshot(null, ArgumentLines(call.Arguments), [], []);
        }
        else
        {
            var taken = await capability.SnapshotAsync(call);
            if (taken.IsFailed)
            {
                return RefuseWithHandlerMessage(action, AiRefusalReasons.TargetNotFound, SafeMessage(taken));
            }

            snapshot = taken.Value;
        }

        var stateJson = AiCanonicalJson.Canonicalize(snapshot.State);
        var request = new AiReviewRequest(call.TenantId, action.UserId, capability.Name, action.ArgumentsJson, modelFindings, modelFindingsBytes);
        var review = capability.ChecksReview ? await reviewer.ReviewAsync(request, call.CancellationToken) : null;
        var bound = capability.ChecksReview
            ? await reviewer.FingerprintAsync(request, call.CancellationToken)
            : new AiFingerprintReading.NotApplicable();
        // Only a readable fingerprint is bound. Inputs that could not be read bind nothing, so a later read cannot refuse this confirmation.
        var boundFingerprint = bound is AiFingerprintReading.Fingerprint readable ? readable.Value : null;
        var inputsPart = boundFingerprint is null ? string.Empty : $"\n{boundFingerprint}";
        var targetHash = AiContentHash.Sha256Hex($"{action.ArgsHash}\n{stateJson}{inputsPart}");
        var targetRefId = capability.StoreTargetRefId && snapshot.TargetIds.Count > 0 ? (Guid?)snapshot.TargetIds[0] : null;
        var summaryJson = JsonSerializer.Serialize(
            new
            {
                lines = snapshot.Lines.Select(line => new { line.Label, line.Value }),
                consequences = snapshot.Consequences,
            },
            AiJson.Options);

        // The stored report carries the fingerprint the confirmation bound: the decision compares against it and only against it.
        var reviewJson = review is null ? null : JsonSerializer.Serialize(review with { Fingerprint = boundFingerprint }, AiJson.Options);
        action.RequestConfirmation(targetHash, summaryJson, now.AddMinutes(limits.ConfirmationTtlMinutes), reviewJson, targetRefId);
        Audit(action);
        const string message = "Human confirmation required in the interface.";
        var omitted = review?.OmittedFindings ?? 0;
        var payload = omitted > 0
            ? Json(new { status = "awaiting_confirmation", actionId = action.Id, message, findingsOmitted = omitted })
            : Json(new { status = "awaiting_confirmation", actionId = action.Id, message });
        return new AiToolResult("awaiting_confirmation", payload, action);
    }

    /// <summary>Refuses with a harness-written message: the reason is a stable code and the text is ours.</summary>
    private AiToolResult Refuse(AiActionRecord action, string reason, string message, string? code = null)
    {
        action.RecordRefusal(reason);
        Audit(action);
        var error = new AiToolError("refused", code ?? reason, message);
        return new AiToolResult("refused", Json(error.ToPayload(reason)), action);
    }

    /// <summary>Refuses with a message that came from a handler: it is data for the model, so it stays inside the untrusted envelope.</summary>
    private AiToolResult RefuseWithHandlerMessage(AiActionRecord action, string reason, string message)
    {
        action.RecordRefusal(reason);
        Audit(action);
        return new AiToolResult("refused", AiUntrustedData.WrapFailure(untrustedDataSource, "refused", reason, message), action);
    }

    /// <summary>Closes a running action as failed: no row stays in Running, and the model receives the failure as untrusted data.</summary>
    private AiToolResult CloseFailed(AiActionRecord action, string reason, string message)
    {
        action.Fail(reason, message);
        Audit(action);
        return new AiToolResult("failed", AiUntrustedData.WrapFailure(untrustedDataSource, "failed", reason, message), action);
    }

    /// <summary>Closes a running write whose outcome is unknown: it is never retried, and a read-only check decides later.</summary>
    private AiToolResult CloseUncertain(AiActionRecord action, string reason)
    {
        action.NeedVerification(reason);
        Audit(action);
        return new AiToolResult(
            "needs_verification",
            Json(new { status = "needs_verification", reason, message = "Uncertain result: the real state will be checked before any new attempt." }),
            action);
    }
}
