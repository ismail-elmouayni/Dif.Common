namespace Dif.Common.Emailing.Contracts;

/// <summary>
/// Replaces the content of one template. <see cref="Version"/> is the version the operator edited (optimistic concurrency);
/// the <c>If-Match</c> header may carry it instead. Templates are update-only: the id comes from the route.
/// </summary>
public sealed record UpdateEmailTemplateRequest(
    int? Version,
    string Name,
    string Subject,
    string TextBody,
    string HtmlBody,
    IReadOnlyList<string> RequiredKeys);
