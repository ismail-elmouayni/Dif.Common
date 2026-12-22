using System.Text.Json;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Actions;

namespace Dif.Common.AiHarness.Application.Actions;

/// <summary>
/// Maps the action records to their Contracts. The confirmation summary and the review are read from the stored JSON, never recomputed, so every
/// read of an action shows the same findings. A key or a credential is never part of an action.
/// </summary>
public static class AiActionMapping
{
    private sealed record StoredSummary(IReadOnlyList<StoredLine>? Lines, IReadOnlyList<string>? Consequences);

    private sealed record StoredLine(string Label, string Value);

    public static AiActionResponse ToResponse(AiActionRecord action)
    {
        var summary = ReadSummary(action.ConfirmationSummaryJson);
        var review = ReadReview(action.ReviewJson);
        return new AiActionResponse(
            action.Id,
            action.ConversationId,
            action.Capability,
            action.EffectLevel.ToString(),
            action.PolicyDecision.ToString(),
            action.Status.ToString(),
            action.ReasonCode,
            action.ResultSummary,
            action.TargetObjectIds,
            summary.Lines,
            summary.Consequences,
            action.EffectLevel == Domain.Enums.AiEffectLevel.Transmit,
            action.ExpiresAt,
            action.CreatedAt,
            review?.Items ?? [],
            review?.Checks ?? [],
            action.TargetRefId);
    }

    public static AiActionAuditResponse ToAuditResponse(AiActionRecord action)
    {
        var review = ReadReview(action.ReviewJson);
        return new AiActionAuditResponse(
            action.Id,
            action.UserId,
            action.ConversationId,
            action.Provider.Value,
            action.ModelId,
            action.Capability,
            action.EffectLevel.ToString(),
            action.PolicyDecision.ToString(),
            action.Status.ToString(),
            action.ReasonCode,
            action.ArgsSummary,
            action.ResultSummary,
            action.CreatedAt,
            action.ConfirmedAt,
            action.AccessMode.ToString(),
            action.DeclaredClientName,
            review?.Items ?? []);
    }

    public static PendingAiActionDto ToPending(AiActionRecord action)
    {
        var review = ReadReview(action.ReviewJson);
        return new PendingAiActionDto(
            action.Id,
            action.Capability,
            action.TargetRefId,
            action.CreatedAt,
            action.ExpiresAt,
            review?.Items ?? [],
            review?.Checks ?? []);
    }

    private static (IReadOnlyList<AiConfirmationLineDto> Lines, IReadOnlyList<string> Consequences) ReadSummary(string? json)
    {
        var stored = Parse<StoredSummary>(json);
        var lines = (stored?.Lines ?? []).Select(line => new AiConfirmationLineDto(line.Label, line.Value)).ToList();
        return (lines, stored?.Consequences ?? []);
    }

    private static AiReviewReport? ReadReview(string? json) => Parse<AiReviewReport>(json);

    /// <summary>The fingerprint a confirmation bound, read from its stored review; null when it bound none (no review, or inputs not readable then).</summary>
    internal static string? BoundFingerprint(string? reviewJson) => ReadReview(reviewJson)?.Fingerprint;

    private static T? Parse<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, AiJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
