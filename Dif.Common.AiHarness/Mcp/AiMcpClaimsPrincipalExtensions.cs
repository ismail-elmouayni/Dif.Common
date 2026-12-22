using System.Security.Claims;
using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>The claim checks of an MCP token: its audience and its scopes.</summary>
public static class AiMcpClaimsPrincipalExtensions
{
    /// <summary>True when the token's <c>aud</c> claim names the audience.</summary>
    public static bool HasAudience(this ClaimsPrincipal principal, string audience) =>
        principal.FindAll("aud").Any(claim => string.Equals(claim.Value, audience, StringComparison.Ordinal));

    /// <summary>True when the token's <c>scope</c> (or <c>scp</c>) claim holds the scope, space-separated or repeated.</summary>
    public static bool HasScope(this ClaimsPrincipal principal, string scope) =>
        principal.FindAll(AiMcpClaims.Scope)
            .Concat(principal.FindAll("scp"))
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Any(value => string.Equals(value, scope, StringComparison.Ordinal));
}
