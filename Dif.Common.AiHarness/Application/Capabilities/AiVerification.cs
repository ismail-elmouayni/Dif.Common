namespace Dif.Common.AiHarness.Application.Capabilities;

/// <summary>Outcome of a read-only verification. <see cref="Summary"/> is a short text shown to the user.</summary>
public sealed record AiVerification(AiVerificationState State, string Summary, IReadOnlyList<Guid> TargetIds);
