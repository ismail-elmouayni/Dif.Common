namespace Dif.Common.Emailing.Contracts;

/// <summary>
/// The effective SMTP configuration without any secret. The password is reported only as <see cref="HasPassword"/>.
/// <see cref="Source"/> is <c>baseline</c> (appsettings <c>Email</c> section) or <c>override</c> (persisted by the operator).
/// </summary>
public sealed record EmailServerResponse(
    string Host,
    int Port,
    string SecureSocket,
    bool AuthenticationEnabled,
    bool HasUserName,
    bool HasPassword,
    string FromAddress,
    string PublicBaseUrl,
    string Source,
    DateTimeOffset? OverrideUpdatedAt,
    string? OverrideUpdatedBy,
    DateTimeOffset? OverrideExpiresAt);
