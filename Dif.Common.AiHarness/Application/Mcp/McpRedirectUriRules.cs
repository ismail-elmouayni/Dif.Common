using Dif.Common.ResultExtensions.Errors;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// Redirection URIs and declared names of a dynamically registered client. A URI is HTTPS, or HTTP on a loopback host only; a fragment, a wildcard or
/// any other scheme is refused, so an authorization code can only reach the client that asked for it.
/// </summary>
public static class McpRedirectUriRules
{
    public const int MaxNameLength = 100;
    public const string DefaultName = "MCP client";
    private const int _maxUriLength = 2048;

    public static Result<IReadOnlyList<string>> Validate(IReadOnlyList<string>? redirectUris, int maxRedirectUris)
    {
        if (redirectUris is null || redirectUris.Count == 0)
        {
            return Result.Fail(new ValidationError("At least one redirect URI is required.", "RedirectUris"));
        }

        if (redirectUris.Count > maxRedirectUris)
        {
            return Result.Fail(new ValidationError($"At most {maxRedirectUris} redirect URIs are allowed.", "RedirectUris"));
        }

        var accepted = new List<string>();
        foreach (var raw in redirectUris)
        {
            var trimmed = raw?.Trim() ?? string.Empty;
            if (!IsAcceptable(trimmed))
            {
                return Result.Fail(new ValidationError(
                    "A redirect URI is not accepted (HTTPS, or HTTP on a loopback host, without fragment or wildcard).",
                    "RedirectUris"));
            }

            if (!accepted.Contains(trimmed, StringComparer.Ordinal))
            {
                accepted.Add(trimmed);
            }
        }

        return Result.Ok<IReadOnlyList<string>>(accepted);
    }

    /// <summary>The name the client declared, without control characters, trimmed and bounded. A blank name becomes a generic one.</summary>
    public static string CleanName(string? declared)
    {
        var printable = new string((declared ?? string.Empty).Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (printable.Length == 0)
        {
            return DefaultName;
        }

        return printable.Length <= MaxNameLength ? printable : printable[..MaxNameLength];
    }

    private static bool IsAcceptable(string uriText)
    {
        if (uriText.Length == 0 || uriText.Length > _maxUriLength || uriText.Contains('*') || uriText.Contains('#'))
        {
            return false;
        }

        if (!Uri.TryCreate(uriText, UriKind.Absolute, out var uri) || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
        {
            return false;
        }

        return uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && IsLoopback(uri.Host));
    }

    private static bool IsLoopback(string host) =>
        host is "localhost" or "127.0.0.1" or "[::1]" or "::1";
}
