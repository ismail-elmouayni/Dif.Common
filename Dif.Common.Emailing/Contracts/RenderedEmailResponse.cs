namespace Dif.Common.Emailing.Contracts;

public sealed record RenderedEmailResponse(string Subject, string TextBody, string HtmlBody);
