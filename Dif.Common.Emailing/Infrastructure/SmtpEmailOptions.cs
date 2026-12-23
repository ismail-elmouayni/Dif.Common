namespace Dif.Common.Emailing.Infrastructure;

using MailKit.Security;

/// <summary>SMTP relay settings bound from <c>Email</c> configuration. Credentials come from user-secrets or a vault, never source control.</summary>
public sealed class SmtpEmailOptions
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary>Transport security. STARTTLS by default; <c>None</c> only for a local development mail catcher.</summary>
    public SecureSocketOptions SecureSocket { get; set; } = SecureSocketOptions.StartTls;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Public base URL of the Web app, used to build the links of the messages.</summary>
    public string PublicBaseUrl { get; set; } = string.Empty;
}
