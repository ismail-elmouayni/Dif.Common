namespace Dif.Common.Emailing.Contracts;

/// <summary>The correlation id is also set on the message (X-Correlation-Id header) to match it in Mailpit or provider logs.</summary>
public sealed record SendTestEmailResponse(string CorrelationId, string Message);
