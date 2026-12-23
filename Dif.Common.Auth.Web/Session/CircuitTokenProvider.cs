namespace Dif.Common.Auth.Web.Session;

using System.Globalization;
using System.Security.Claims;
using Dif.Common.Auth.Client.Session;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;

/// <summary>
/// Circuit-scoped (one per Blazor Server circuit) in-memory holder of the signed-in user's tokens. It is the single
/// source <see cref="BearerTokenHandler"/> reads from and writes refreshed tokens to.
/// <para>
/// Inside an interactive circuit there is no HTTP request, so tokens reach the circuit through the
/// authenticated principal (<see cref="AuthenticationStateProvider"/>), which the OIDC <c>OnTokenValidated</c> event
/// populates with the token claims (<see cref="AccessTokenClaim"/>, <see cref="RefreshTokenClaim"/>,
/// <see cref="ExpiresAtClaim"/>). Code that does run inside an HTTP request (the <c>/Account/Logout</c> endpoint) seeds
/// the provider explicitly with <see cref="Set"/>. HTTP endpoints use the current authenticated request principal.
/// </para>
/// </summary>
public sealed class CircuitTokenProvider(AuthenticationStateProvider authenticationStateProvider, IHttpContextAccessor? httpContextAccessor = null)
{
    public const string AccessTokenClaim = "access_token";
    public const string RefreshTokenClaim = "refresh_token";
    public const string ExpiresAtClaim = "expires_at";

    private AccessTokens? _tokens;
    private bool _loaded;

    /// <summary>Returns the current tokens, loading them from the authenticated principal on first use. Null when anonymous.</summary>
    public async Task<AccessTokens?> GetAsync()
    {
        if (_loaded)
        {
            return _tokens;
        }

        if (httpContextAccessor?.HttpContext is { } httpContext)
        {
            _tokens = FromPrincipal(httpContext.User);
        }
        else
        {
            var state = await authenticationStateProvider.GetAuthenticationStateAsync();
            _tokens = FromPrincipal(state.User);
        }
        _loaded = true;
        return _tokens;
    }

    /// <summary>Replaces the held tokens, e.g. after a successful refresh or when seeded from an HTTP request.</summary>
    public void Set(AccessTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        _tokens = tokens;
        _loaded = true;
    }

    /// <summary>True for the three claim types that carry the token set.</summary>
    public static bool IsTokenClaim(string claimType) =>
        claimType is AccessTokenClaim or RefreshTokenClaim or ExpiresAtClaim;

    /// <summary>The claims that store a token set in a principal (used by OnTokenValidated and the cookie refresh).</summary>
    public static IEnumerable<Claim> ToClaims(AccessTokens tokens)
    {
        yield return new Claim(AccessTokenClaim, tokens.AccessToken);
        if (!string.IsNullOrEmpty(tokens.RefreshToken))
        {
            yield return new Claim(RefreshTokenClaim, tokens.RefreshToken);
        }

        yield return new Claim(ExpiresAtClaim, tokens.ExpiresAt.ToString("o", CultureInfo.InvariantCulture));
    }

    /// <summary>Reads the token set from a principal's claims. Null when there is no access token.</summary>
    public static AccessTokens? FromPrincipal(ClaimsPrincipal user)
    {
        var accessToken = user.FindFirst(AccessTokenClaim)?.Value;
        if (string.IsNullOrEmpty(accessToken))
        {
            return null;
        }

        var refreshToken = user.FindFirst(RefreshTokenClaim)?.Value;
        var expiresAtRaw = user.FindFirst(ExpiresAtClaim)?.Value;
        var expiresAt = DateTimeOffset.TryParse(
            expiresAtRaw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var parsed)
            ? parsed
            : DateTimeOffset.MinValue; // unreadable expiry is treated as expired, so the next call refreshes

        return new AccessTokens(accessToken, refreshToken, expiresAt);
    }
}
