namespace Dif.Common.Emailing.Contracts;

/// <summary>Result of a connect, TLS and authentication check. No mail is sent.</summary>
public sealed record EmailServerCheckResponse(bool Succeeded, IReadOnlyList<EmailCheckStepResponse> Steps, long ElapsedMs);

/// <summary>
/// One step of the check. <see cref="Code"/> is a sanitized failure code when <see cref="Ok"/> is false. A step that does not apply
/// (TLS on a plain socket) is <see cref="Skipped"/>: it is neither reported as ok nor as a failure.
/// </summary>
public sealed record EmailCheckStepResponse(string Name, bool Ok, string? Code, bool Skipped = false);
