namespace Dif.Common.Auth.Web.Session;

using System.Globalization;
using System.Security.Claims;
using Dif.Common.Auth.Client.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

/// <summary>
/// Cookie <c>OnValidatePrincipal</c> step: runs on every HTTP request that validates the auth cookie (circuit
/// negotiation, full page reloads, new tabs). When the access token is near expiry it refreshes once and re-issues the
/// cookie with the rotated tokens, so the cookie never holds a stale, already-rotated refresh token.
/// </summary>
public static class CookieTokenRefresh
{
    private static readonly TimeSpan _expiryBuffer = TimeSpan.FromSeconds(60);

    public static async Task ValidateAsync(CookieValidatePrincipalContext context, OidcTokenRefresher refresher)
    {
        var principal = context.Principal;
        if (principal?.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
        {
            return;
        }

        var current = CircuitTokenProvider.FromPrincipal(principal);
        if (current is null || current.ExpiresAt > DateTimeOffset.UtcNow + _expiryBuffer)
        {
            return; // still fresh (or anonymous), nothing to do
        }

        AccessTokens? refreshed;
        try
        {
            refreshed = await refresher.TryRefreshAsync(current.RefreshToken ?? string.Empty);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // API (token endpoint) unreachable or timed out: keep the cookie unchanged so the page still renders and the
            // next request retries. The refresh token was not consumed, so the session is not lost.
            return;
        }

        if (refreshed is null)
        {
            // Refresh token expired, revoked, or already rotated: end the session cleanly (user signs in again).
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        // Keep every non-token claim, replace the token claims, and rebuild the identity with its claim-type settings.
        var kept = principal.Claims.Where(claim => !CircuitTokenProvider.IsTokenClaim(claim.Type));
        var reissued = new ClaimsIdentity(
            kept.Concat(CircuitTokenProvider.ToClaims(refreshed)),
            identity.AuthenticationType,
            identity.NameClaimType,
            identity.RoleClaimType);

        // The ticket properties also carry SaveTokens' copies (read by /Account/Logout), so keep them in step.
        context.Properties?.UpdateTokenValue("access_token", refreshed.AccessToken);
        context.Properties?.UpdateTokenValue("refresh_token", refreshed.RefreshToken ?? string.Empty);
        context.Properties?.UpdateTokenValue("expires_at", refreshed.ExpiresAt.ToString("o", CultureInfo.InvariantCulture));

        context.ReplacePrincipal(new ClaimsPrincipal(reissued));
        context.ShouldRenew = true;
    }
}
