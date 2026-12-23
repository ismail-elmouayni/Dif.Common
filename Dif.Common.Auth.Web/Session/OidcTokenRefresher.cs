namespace Dif.Common.Auth.Web.Session;

using System.Runtime.ExceptionServices;
using Dif.Common.Auth.Client.Session;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

/// <summary>
/// Refreshes the tokens of a session with the client of the OpenID Connect scheme. Shared by the in-circuit <see cref="BearerTokenHandler"/>
/// and the cookie check, so both refresh the same way and share one call per refresh token (single use on the server).
/// </summary>
public sealed class OidcTokenRefresher(IHttpClientFactory httpClientFactory, IOptionsMonitor<OpenIdConnectOptions> oidcOptions)
{
    /// <summary>Name of the plain <see cref="HttpClient"/> of <c>/connect/token</c>. It must not carry <see cref="BearerTokenHandler"/>.</summary>
    public const string TokenClientName = "oidc-token";

    private readonly SharedRefresh _shared = new();
    private readonly OAuthTokenClient _tokenClient = new(RefreshPolicy.AnyRefusal);

    /// <summary>
    /// Returns the new tokens, or null when the server refuses the refresh token (expired, revoked or reused). Throws the network failure when
    /// the server cannot be reached: the refresh token is not consumed and the next call tries again.
    /// </summary>
    public async Task<AccessTokens?> TryRefreshAsync(string refreshToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return null;
        }

        var result = await _shared.RefreshAsync(refreshToken, CallTokenEndpointAsync);
        if (result.Failure is { } failure)
        {
            ExceptionDispatchInfo.Throw(failure);
        }

        return result.Tokens;
    }

    private async Task<OAuthTokenResult> CallTokenEndpointAsync(string refreshToken)
    {
        var oidc = oidcOptions.Get(AuthWebDefaults.OidcScheme);
        using var http = httpClientFactory.CreateClient(TokenClientName);
        return await _tokenClient.RefreshAsync(http, new OAuthClientCredentials(oidc.ClientId ?? string.Empty, oidc.ClientSecret), refreshToken);
    }
}
