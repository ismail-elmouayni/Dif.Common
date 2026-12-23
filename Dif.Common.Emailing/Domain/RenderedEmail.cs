namespace Dif.Common.Emailing.Domain;

/// <summary>The rendered subject and both bodies. Holds content (links, tokens): never log it.</summary>
public sealed record RenderedEmail(string Subject, string TextBody, string HtmlBody)
{
    public override string ToString() => "RenderedEmail { Subject = <redacted>, TextBody = <redacted>, HtmlBody = <redacted> }";
}
