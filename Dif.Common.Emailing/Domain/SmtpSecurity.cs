namespace Dif.Common.Emailing.Domain;

/// <summary>Transport security for the SMTP connection. Infrastructure maps these to MailKit's socket options.</summary>
public enum SmtpSecurity
{
    None,
    Auto,
    SslOnConnect,
    StartTls,
    StartTlsWhenAvailable,
}
