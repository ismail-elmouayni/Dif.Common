namespace Dif.Common.Emailing.Contracts;

/// <summary>A catalog template as the operator sees it. Bodies are returned as stored (placeholders unresolved).</summary>
public sealed record EmailTemplateResponse(
    string Id,
    string Name,
    string Subject,
    string TextBody,
    string HtmlBody,
    IReadOnlyList<string> RequiredKeys,
    int Version);
