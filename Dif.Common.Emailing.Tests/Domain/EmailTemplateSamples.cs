namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Support;

/// <summary>Valid catalog-shaped templates and contexts shared by the Emailing domain tests.</summary>
internal static class EmailTemplateSamples
{
    public const string ResetUrl = "https://app.example.test/password-reset/confirm?email=a%40example.test&token=abc";

    public static readonly string[] ResetKeys = ["recovery_url", "validity_duration"];

    public static readonly string[] ConfirmationKeys = ["confirmation_url"];

    public static readonly string[] ChangedKeys = ["changed_at"];

    public static EmailTemplate ResetTemplate(string text = "Lien : {{recovery_url}} ({{validity_duration}})", string html = "<a href=\"{{recovery_url}}\">Reinitialiser</a> {{validity_duration}}") =>
        EmailTemplate.Create(EmailTemplateIds.Definitions, EmailTemplateIds.PasswordReset, "Reinitialisation", "Reinitialisez votre mot de passe", text, html, ResetKeys, 1).Value;

    public static EmailTemplateExecutionContext ResetContext(string validity = "60 minutes", string url = ResetUrl) =>
        Context(("recovery_url", url), ("validity_duration", validity));

    public static EmailTemplateExecutionContext Context(params (string Key, string Value)[] values) =>
        EmailTemplateExecutionContext.Create(values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)).Value;
}
