namespace Dif.Common.Emailing.Domain;

using System.Net;
using System.Text.RegularExpressions;
using FluentResults;

/// <summary>
/// Syntax and invariants of an SMTP configuration without its password. Host allow-lists and DNS safety are I/O and live in
/// Application policy; this type only rejects values that cannot be a server address, a port or a sender.
/// </summary>
public sealed class EmailServerSettings
{
    private const int _maxHostLength = 253;
    private static readonly Regex _hostLabels = new(
        "^[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$",
        RegexOptions.CultureInvariant);

    private EmailServerSettings(
        string host,
        int port,
        SmtpSecurity security,
        string? userName,
        string fromAddress,
        string publicBaseUrl)
    {
        Host = host;
        Port = port;
        Security = security;
        UserName = userName;
        FromAddress = fromAddress;
        PublicBaseUrl = publicBaseUrl;
    }

    public string Host { get; }

    public int Port { get; }

    public SmtpSecurity Security { get; }

    public string? UserName { get; }

    public string FromAddress { get; }

    public string PublicBaseUrl { get; }

    /// <summary>Validates a complete configuration. <paramref name="isDevelopment"/> allows http links and is the only relaxation.</summary>
    public static Result<EmailServerSettings> Create(
        string host,
        int port,
        SmtpSecurity security,
        string? userName,
        string fromAddress,
        string publicBaseUrl,
        bool isDevelopment)
    {
        var trimmedHost = (host ?? string.Empty).Trim();
        if (!IsPlainHost(trimmedHost))
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidHost, "The SMTP host must be a host name or an IP address without scheme or path.", nameof(Host)));
        }

        if (port is < 1 or > 65535)
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidPort, "The SMTP port must be between 1 and 65535.", nameof(Port)));
        }

        if (!Enum.IsDefined(security))
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidSecurity, "The transport security is not supported.", "SecureSocket"));
        }

        // A password sent in clear text is only acceptable on a local development server.
        if (security == SmtpSecurity.None && !isDevelopment && !string.IsNullOrWhiteSpace(userName))
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidSecurity, "Credentials require an encrypted transport outside development.", "SecureSocket"));
        }

        var sender = EmailAddress.Normalize(fromAddress, nameof(FromAddress));
        if (sender.IsFailed)
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidFromAddress, "The sender address is not a valid email address.", nameof(FromAddress)));
        }

        var baseUrl = NormalizeBaseUrl(publicBaseUrl, isDevelopment);
        if (baseUrl is null)
        {
            return Result.Fail<EmailServerSettings>(EmailingErrors.Problem(EmailingErrors.InvalidPublicBaseUrl, "The public base URL must be an absolute HTTPS URL without query or fragment.", nameof(PublicBaseUrl)));
        }

        var user = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
        return Result.Ok(new EmailServerSettings(trimmedHost, port, security, user, sender.Value, baseUrl));
    }

    public override string ToString() =>
        $"EmailServerSettings {{ Host = {Host}, Port = {Port}, Security = {Security}, UserName = {(UserName is null ? "<absent>" : "<present>")}, FromAddress = <redacted>, PublicBaseUrl = <redacted> }}";

    private static bool IsPlainHost(string host)
    {
        if (host.Length == 0 || host.Length > _maxHostLength)
        {
            return false;
        }

        if (host.Contains(':', StringComparison.Ordinal) && IPAddress.TryParse(host, out _))
        {
            return true;
        }

        return _hostLabels.IsMatch(host);
    }

    private static string? NormalizeBaseUrl(string value, bool isDevelopment)
    {
        if (!Uri.TryCreate((value ?? string.Empty).Trim(), UriKind.Absolute, out var uri) || uri.Host.Length == 0)
        {
            return null;
        }

        var secure = uri.Scheme == Uri.UriSchemeHttps;
        var developmentHttp = isDevelopment && uri.Scheme == Uri.UriSchemeHttp;
        if (!secure && !developmentHttp)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || uri.UserInfo.Length > 0)
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }
}
