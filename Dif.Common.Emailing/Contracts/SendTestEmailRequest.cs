namespace Dif.Common.Emailing.Contracts;

/// <summary>One test email to an approved recipient. <see cref="TemplateId"/> defaults to the test template of the host.</summary>
public sealed record SendTestEmailRequest(string To, string? TemplateId)
{
    public override string ToString() =>
        $"SendTestEmailRequest {{ To = <redacted>, TemplateId = {TemplateId ?? "<default>"} }}";
}
