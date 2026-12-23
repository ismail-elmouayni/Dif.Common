namespace Dif.Common.Emailing.Domain;

/// <summary>
/// A message the host writes itself, outside the template catalog. Without <see cref="HtmlBody"/> it is a plain text message; without
/// <see cref="SenderName"/> it carries the sender address only. <see cref="Kind"/> is the only value written to the logs: give it a fixed
/// identifier, never an address or content.
/// </summary>
public sealed record ComposedEmail(
    string To,
    string Subject,
    string TextBody,
    string? HtmlBody = null,
    string? SenderName = null,
    string Kind = ComposedEmail.DefaultKind)
{
    public const string DefaultKind = "composed";

    public override string ToString() =>
        $"ComposedEmail {{ Kind = {Kind}, To = <redacted>, Subject = <redacted>, TextBody = <redacted>, HtmlBody = {(HtmlBody is null ? "<absent>" : "<redacted>")} }}";
}
