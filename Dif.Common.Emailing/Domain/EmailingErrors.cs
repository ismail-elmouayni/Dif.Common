namespace Dif.Common.Emailing.Domain;

using FluentResults;

/// <summary>
/// Stable, sanitized error codes for the emailing domain and its ports. The code travels in the <see cref="CodeKey"/> metadata so
/// the Application layer and the API can map it without parsing messages. Messages never contain content, addresses or secrets.
/// </summary>
public static class EmailingErrors
{
    public const string CodeKey = "Code";

    /// <summary>Metadata key naming the offending input property (same key as the Dif.Common ValidationError).</summary>
    public const string PropertyNameKey = "PropertyName";

    public const string UnknownTemplateId = "template_unknown_id";
    public const string TemplateNotFound = "template_not_found";
    public const string ContentRequired = "content_required";
    public const string VersionInvalid = "version_invalid";
    public const string VersionRequired = "version_required";
    public const string VersionConflict = "version_conflict";
    public const string KeyInvalid = "key_invalid";
    public const string PlaceholderMalformed = "placeholder_malformed";
    public const string KeyUndeclared = "key_undeclared";
    public const string KeyUnused = "key_unused";
    public const string KeyMissing = "key_missing";
    public const string MandatoryKeyMissing = "mandatory_key_missing";
    public const string LinkPlaceholderMissing = "link_placeholder_missing";
    public const string UrlInvalid = "url_invalid";
    public const string SubjectNewline = "subject_newline";
    public const string SecretDetected = "secret_detected";
    public const string InvalidHost = "invalid_host";
    public const string InvalidPort = "invalid_port";
    public const string InvalidSecurity = "invalid_secure_socket";
    public const string InvalidFromAddress = "invalid_from_address";
    public const string PasswordRequired = "password_required";
    public const string InvalidPublicBaseUrl = "invalid_public_base_url";
    public const string HostNotAllowed = "host_not_allowed";
    public const string RecipientNotAllowed = "recipient_not_allowed";
    public const string CatalogInvalid = "catalog_invalid";
    public const string CatalogUnavailable = "catalog_unavailable";
    public const string CatalogWriteFailed = "catalog_write_failed";
    public const string PasswordUnreadable = "password_unreadable";
    public const string PasswordProtectionUnavailable = "password_protection_unavailable";
    public const string ServerNotConfigured = "server_not_configured";
    public const string ServerWriteFailed = "server_write_failed";
    public const string ServerConflict = "server_conflict";
    public const string SmtpFailed = "smtp_failed";

    /// <summary>Builds a domain error with a stable code and, for input problems, the offending property name.</summary>
    public static Error Problem(string code, string message, string? propertyName = null)
    {
        var error = new Error(message).WithMetadata(CodeKey, code);
        return propertyName is null ? error : error.WithMetadata(PropertyNameKey, propertyName);
    }

    /// <summary>The stable code of an error built by <see cref="Problem"/>, or null for other errors.</summary>
    public static string? CodeOf(IError error) =>
        error.Metadata.TryGetValue(CodeKey, out var code) ? code as string : null;
}
