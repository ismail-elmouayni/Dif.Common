namespace Dif.Common.Auth.Web.Session;

/// <summary>
/// Settings of the password recovery pages (<c>Recovery</c> section). <see cref="SignInUrl"/> is the target of every
/// "back to sign in" link, so it is configured rather than derived from the request.
/// </summary>
public sealed class RecoveryOptions
{
    public const string SectionName = "Recovery";

    /// <summary>Web challenge endpoint of the default deployment.</summary>
    public const string DefaultSignInUrl = AuthWebDefaults.LoginPath;

    public string SignInUrl { get; set; } = DefaultSignInUrl;

    /// <summary>
    /// Accepts a local path (one leading slash) or an absolute http(s) URL. Protocol-relative and backslash forms, other
    /// schemes and empty values are refused, so a configuration typo cannot send users to an unexpected target.
    /// </summary>
    public static bool IsValidSignInUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (value.StartsWith('/'))
        {
            return !value.StartsWith("//", StringComparison.Ordinal) && !value.StartsWith("/\\", StringComparison.Ordinal);
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
    }
}
