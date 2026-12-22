using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>What the host review needs to know about a proposed action: the tenant and user, the capability and its canonical arguments.</summary>
public sealed record AiReviewRequest(Guid TenantId, Guid UserId, string Capability, string ArgumentsJson, JsonNode? ModelFindings);

/// <summary>A review report of a proposed action: its findings, its checks, and the fingerprint the decision re-checks.</summary>
public sealed record AiReviewReport(
    IReadOnlyList<AiReviewItemDto> Items,
    IReadOnlyList<AiReviewCheckDto> Checks,
    string Fingerprint);

/// <summary>
/// Optional host review of a proposed action (for example a consistency check on the target object). The package stores the report as JSON on the
/// action, exposes it in the DTOs, and re-checks <see cref="FingerprintAsync"/> at decision time.
/// </summary>
public interface IAiReviewer
{
    /// <summary>Builds the report at confirmation time; null when the host has nothing to report.</summary>
    Task<AiReviewReport?> ReviewAsync(AiReviewRequest request, CancellationToken cancellationToken);

    /// <summary>A cheap fingerprint of the state the review saw; a change since confirmation refuses the action.</summary>
    Task<string?> FingerprintAsync(AiReviewRequest request, CancellationToken cancellationToken);
}

/// <summary>Fail-closed default: no review is produced and no fingerprint is compared.</summary>
public sealed class UnavailableAiReviewer : IAiReviewer
{
    public Task<AiReviewReport?> ReviewAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<AiReviewReport?>(null);

    public Task<string?> FingerprintAsync(AiReviewRequest request, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);
}
