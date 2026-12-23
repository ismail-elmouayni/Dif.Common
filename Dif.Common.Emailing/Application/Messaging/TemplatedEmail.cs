namespace Dif.Common.Emailing.Application.Messaging;

using Dif.Common.Emailing.Domain;

/// <summary>
/// A message built from a catalog template and a trusted context. The recipient, the context and the rendered content can all carry
/// addresses or single-use links, so <see cref="ToString"/> prints none of them.
/// </summary>
public sealed record TemplatedEmail(string To, string TemplateId, EmailTemplateExecutionContext Context, string? CorrelationId = null)
{
    public override string ToString() =>
        $"TemplatedEmail {{ TemplateId = {TemplateId}, To = <redacted>, Context = <redacted>, CorrelationId = {CorrelationId ?? "<none>"} }}";
}
