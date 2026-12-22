using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>What the host review needs to know about a proposed action: the tenant and user, the capability and its canonical arguments.</summary>
/// <param name="ModelFindingsBytes">The UTF-8 size of the findings as the model sent them (raw text, so whitespace counts); null when the size is unknown.</param>
public sealed record AiReviewRequest(
    Guid TenantId,
    Guid UserId,
    string Capability,
    string ArgumentsJson,
    JsonNode? ModelFindings,
    int? ModelFindingsBytes = null);

/// <summary>
/// A review report of a proposed action: its findings and its checks. <see cref="Fingerprint"/> is the fingerprint of the inputs the review read, or
/// null when the host could not read them (nothing is bound then). The package writes the fingerprint the confirmation bound over this value.
/// <see cref="OmittedFindings"/> counts the model findings the host dropped (invalid or oversized). The confirmation result reports it to the model as
/// <c>findingsOmitted</c>; it is never stored with the report.
/// </summary>
public sealed record AiReviewReport(
    IReadOnlyList<AiReviewItemDto> Items,
    IReadOnlyList<AiReviewCheckDto> Checks,
    string? Fingerprint,
    [property: JsonIgnore] int OmittedFindings = 0);

/// <summary>
/// The answer of <see cref="IAiReviewer.FingerprintAsync"/>. It keeps three cases apart: a host with nothing to compare, the fingerprint of the inputs,
/// and inputs that could not be read right now (a temporary failure, which is not a change of the data and must never refuse an action).
/// </summary>
public abstract record AiFingerprintReading
{
    /// <summary>The host has no inputs to bind for this action: nothing is bound and nothing is compared.</summary>
    public sealed record NotApplicable : AiFingerprintReading;

    /// <summary>The inputs were read; <paramref name="Value"/> is their fingerprint.</summary>
    public sealed record Fingerprint(string Value) : AiFingerprintReading;

    /// <summary>The inputs could not be read. The decision is retried later; the action is neither refused nor executed.</summary>
    public sealed record Unavailable : AiFingerprintReading;
}

/// <summary>
/// Optional host review of a proposed action (for example a consistency check on the target object). The package stores the report as JSON on the
/// action, exposes it in the DTOs, and re-checks <see cref="FingerprintAsync"/> at decision time when the confirmation bound a fingerprint.
/// </summary>
public interface IAiReviewer
{
    /// <summary>Builds the report at confirmation time; null when the host has nothing to report.</summary>
    Task<AiReviewReport?> ReviewAsync(AiReviewRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The fingerprint of the state the review saw. A different fingerprint at decision time refuses the action as <c>data_changed</c>;
    /// <see cref="AiFingerprintReading.Unavailable"/> makes the decision retryable instead.
    /// </summary>
    Task<AiFingerprintReading> FingerprintAsync(AiReviewRequest request, CancellationToken cancellationToken);
}

/// <summary>Fail-closed default: no review is produced and no fingerprint is compared.</summary>
public sealed class UnavailableAiReviewer : IAiReviewer
{
    public Task<AiReviewReport?> ReviewAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<AiReviewReport?>(null);

    public Task<AiFingerprintReading> FingerprintAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<AiFingerprintReading>(new AiFingerprintReading.NotApplicable());
}
