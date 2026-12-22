using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Mcp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Dif.Common.AiHarness.TestHost;

/// <summary>
/// The test bearer scheme: the host identity of the test host and the token validation scheme of the MCP server. Tokens are issued by the tests
/// (<see cref="Issue"/>) and carry the claims a real identity system would: the subject, the MCP connection, the audience and the scopes.
/// </summary>
public static class TestBearer
{
    public const string Scheme = "TestBearer";

    private const string _prefix = "tb1.";
    private const char _separator = '\n';

    /// <summary>Issues a bearer token for a subject. Without a connection id the token is a plain host session (no MCP access).</summary>
    public static string Issue(string subject, Guid? connectionId = null, string? audience = null, params string[] scopes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        var payload = string.Join(_separator, subject, connectionId?.ToString("D") ?? string.Empty, audience ?? string.Empty, string.Join(' ', scopes));
        return _prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
    }

    /// <summary>The bearer token of a host user, whose subject is the user id.</summary>
    public static string IssueForUser(Guid userId) => Issue(TestIdentity.SubjectOf(userId));

    internal static bool TryParse(string token, out TestBearerClaims claims)
    {
        claims = default!;
        if (!token.StartsWith(_prefix, StringComparison.Ordinal))
        {
            return false;
        }

        string payload;
        try
        {
            payload = Encoding.UTF8.GetString(Convert.FromBase64String(token[_prefix.Length..]));
        }
        catch (FormatException)
        {
            return false;
        }

        var parts = payload.Split(_separator);
        if (parts.Length != 4 || string.IsNullOrWhiteSpace(parts[0]))
        {
            return false;
        }

        Guid? connection = null;
        if (parts[1].Length > 0)
        {
            if (!Guid.TryParse(parts[1], out var parsed))
            {
                return false;
            }

            connection = parsed;
        }

        claims = new TestBearerClaims(parts[0], connection, parts[2].Length == 0 ? null : parts[2], parts[3].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return true;
    }
}

/// <summary>The claims carried by a test bearer token.</summary>
internal readonly record struct TestBearerClaims(string Subject, Guid? ConnectionId, string? Audience, IReadOnlyList<string> Scopes);

/// <summary>Validates <see cref="TestBearer"/> tokens. A missing token is "no result", a malformed token fails.</summary>
public sealed class TestBearerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string _bearer = "Bearer ";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var header) || !header.ToString().StartsWith(_bearer, StringComparison.Ordinal))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!TestBearer.TryParse(header.ToString()[_bearer.Length..].Trim(), out var token))
        {
            return Task.FromResult(AuthenticateResult.Fail("The test bearer token is malformed."));
        }

        var claims = new List<Claim> { new(AiMcpClaims.Subject, token.Subject) };
        if (token.ConnectionId is { } connection)
        {
            claims.Add(new Claim(McpProtocol.ConnectionClaim, connection.ToString("D")));
        }

        if (token.Audience is not null)
        {
            claims.Add(new Claim("aud", token.Audience));
        }

        claims.AddRange(token.Scopes.Select(scope => new Claim(AiMcpClaims.Scope, scope)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

}

/// <summary>The subject of the test host's identity: the user id, so that no mapping table is needed.</summary>
public static class TestIdentity
{
    public static string SubjectOf(Guid userId) => userId.ToString("D");
}
