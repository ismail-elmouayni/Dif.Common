namespace Dif.Common.AiHarness.Contracts;

/// <summary>
/// One finding of the host review attached to an AI action awaiting confirmation. <see cref="Code"/>, <see cref="Severity"/> and <see cref="Source"/>
/// are stable snake_case values from <see cref="AiNames.Severities"/> and <see cref="AiNames.FindingSources"/> or host codes.
/// <see cref="Message"/> is inert text, never markup.
/// </summary>
public sealed record AiReviewItemDto(string Code, string Severity, string Message, string Source);

/// <summary>State of one host check run when the action was created. <see cref="State"/> is one of <see cref="AiNames.CheckStates"/>.</summary>
public sealed record AiReviewCheckDto(string Name, string State);
