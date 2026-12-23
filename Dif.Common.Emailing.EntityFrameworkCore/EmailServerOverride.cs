namespace Dif.Common.Emailing.EntityFrameworkCore;

/// <summary>
/// The single SMTP override row (<c>Id = 1</c>). <see cref="ProtectedPassword"/> is the envelope of <c>IEmailSecretProtector</c> and is never mapped
/// to a response or a log line. Global setting: it belongs to the application, not to a tenant.
/// </summary>
public sealed class EmailServerOverride
{
    public int Id { get; set; }

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; }

    public string SecureSocket { get; set; } = string.Empty;

    public string? UserName { get; set; }

    public string? ProtectedPassword { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    public string PublicBaseUrl { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBySubject { get; set; } = string.Empty;
}
