namespace Dif.Common.Emailing.Application;

using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;

/// <summary>Projects domain and port values onto the Contracts shapes. Secrets are never projected.</summary>
public static class EmailingMappings
{
    public static EmailTemplateResponse ToResponse(EmailTemplate template) =>
        new(template.Id, template.Name, template.Subject, template.TextBody, template.HtmlBody, template.RequiredKeys, template.Version);

    public static RenderedEmailResponse ToResponse(RenderedEmail rendered) =>
        new(rendered.Subject, rendered.TextBody, rendered.HtmlBody);

    public static EmailServerResponse ToResponse(EffectiveEmailServer server)
    {
        var settings = server.Settings;
        return new EmailServerResponse(
            Host: settings.Host,
            Port: settings.Port,
            SecureSocket: settings.Security.ToString(),
            AuthenticationEnabled: settings.UserName is not null,
            HasUserName: settings.UserName is not null,
            HasPassword: server.HasPassword,
            FromAddress: settings.FromAddress,
            PublicBaseUrl: settings.PublicBaseUrl,
            Source: server.Source == EmailServerSource.Override ? "override" : "baseline",
            OverrideUpdatedAt: server.OverrideUpdatedAt,
            OverrideUpdatedBy: server.OverrideUpdatedBy,
            OverrideExpiresAt: server.OverrideExpiresAt);
    }
}
