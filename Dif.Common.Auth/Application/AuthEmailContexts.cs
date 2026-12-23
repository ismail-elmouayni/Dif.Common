namespace Dif.Common.Auth.Application;

using System.Globalization;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;

/// <summary>
/// Builds the trusted execution contexts. Links are built only from the configured public base URL (never from request headers), and
/// every interpolated identifier or token is URL-encoded so the link survives email clients and URL parsing.
/// </summary>
public static class AuthEmailContexts
{
    public const string RecoveryUrl = "recovery_url";
    public const string ValidityDuration = "validity_duration";
    public const string ConfirmationUrl = "confirmation_url";
    public const string LogoUrl = "logo_url";
    public const string ChangedAt = "changed_at";

    public static Result<EmailTemplateExecutionContext> PasswordReset(AuthEmailOptions options, string publicBaseUrl, string email, string token, TimeSpan lifetime)
    {
        var url = $"{publicBaseUrl}{options.PasswordResetConfirmPath}?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
        return Create(
            (RecoveryUrl, url),
            (ValidityDuration, ValidityText.Format(lifetime)));
    }

    public static Result<EmailTemplateExecutionContext> AccountCreation(AuthEmailOptions options, string publicBaseUrl, string userId, string token)
    {
        var url = $"{publicBaseUrl}{options.ConfirmEmailPath}?userId={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";
        return options.LogoPath is null
            ? Create((ConfirmationUrl, url))
            : Create((ConfirmationUrl, url), (LogoUrl, publicBaseUrl.TrimEnd('/') + options.LogoPath));
    }

    public static Result<EmailTemplateExecutionContext> PasswordChanged(DateTimeOffset changedAt) =>
        Create((ChangedAt, changedAt.UtcDateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC"));

    private static Result<EmailTemplateExecutionContext> Create(params (string Key, string Value)[] values) =>
        EmailTemplateExecutionContext.Create(values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
}
