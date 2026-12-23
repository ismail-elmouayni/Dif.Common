namespace Dif.Common.Auth.Web.Session;

using System.Net;
using System.Net.Http.Headers;

/// <summary>
/// Attaches the access token of the signed-in user to every request to the API and refreshes it in-circuit when
/// it is close to (or past) expiry, for a long-lived circuit that outlives its access token. Tokens come from the
/// circuit-scoped <see cref="CircuitTokenProvider"/>. Anonymous calls pass through unchanged.
/// </summary>
public sealed class BearerTokenHandler(CircuitTokenProvider tokens, OidcTokenRefresher refresher) : DelegatingHandler
{
    private static readonly TimeSpan _expiryBuffer = TimeSpan.FromSeconds(60);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var current = await tokens.GetAsync();
        if (current is null)
        {
            return await base.SendAsync(request, cancellationToken); // anonymous call, passes through unchanged
        }

        if (current.ExpiresAt <= DateTimeOffset.UtcNow + _expiryBuffer)
        {
            var refreshed = await refresher.TryRefreshAsync(current.RefreshToken ?? string.Empty);
            if (refreshed is null)
            {
                // Refresh token expired or revoked: never forward a stale bearer header. The page
                // treats this exactly like a real 401 from the API.
                return new HttpResponseMessage(HttpStatusCode.Unauthorized) { RequestMessage = request };
            }

            tokens.Set(refreshed); // write the rotated set back to the circuit's provider
            current = refreshed;
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.AccessToken);
        return await base.SendAsync(request, cancellationToken);
    }
}
