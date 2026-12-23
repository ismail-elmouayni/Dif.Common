namespace Dif.Common.Auth.Client.Session;

using System.Text.Json;

/// <summary>Exchanges a refresh token at <c>/connect/token</c>, in one call.</summary>
public sealed class OAuthTokenClient(RefreshPolicy policy, TimeProvider? timeProvider = null)
{
    private const int _defaultExpirySeconds = 300;

    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;

    /// <param name="http">A client whose base address is the authorization server. It must not add a bearer token.</param>
    public async Task<OAuthTokenResult> RefreshAsync(HttpClient http, OAuthClientCredentials client, string refreshToken, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(client);

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = client.ClientId,
        };
        if (!string.IsNullOrEmpty(client.ClientSecret))
        {
            form["client_secret"] = client.ClientSecret;
        }

        try
        {
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync("/connect/token", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            return response.IsSuccessStatusCode ? ReadTokens(body, refreshToken) : ReadRefusal(body, response);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return new OAuthTokenResult(OAuthTokenOutcome.Unavailable, Failure: exception);
        }
    }

    private OAuthTokenResult ReadTokens(string body, string presentedRefreshToken)
    {
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var accessToken = root.TryGetProperty("access_token", out var access) ? access.GetString() : null;
        if (string.IsNullOrEmpty(accessToken))
        {
            return WithoutTokens(invalidGrant: false, "The token endpoint answered without an access token.");
        }

        var refreshToken = root.TryGetProperty("refresh_token", out var refresh) ? refresh.GetString() : presentedRefreshToken;
        var expiresIn = root.TryGetProperty("expires_in", out var expiry) ? expiry.GetInt32() : _defaultExpirySeconds;
        return new OAuthTokenResult(OAuthTokenOutcome.Refreshed, new AccessTokens(accessToken, refreshToken, _clock.GetUtcNow().AddSeconds(expiresIn)));
    }

    private OAuthTokenResult ReadRefusal(string body, HttpResponseMessage response) =>
        WithoutTokens(IsInvalidGrant(body), $"The token endpoint answered with status {(int)response.StatusCode}.");

    private OAuthTokenResult WithoutTokens(bool invalidGrant, string reason) => policy == RefreshPolicy.AnyRefusal || invalidGrant
        ? new OAuthTokenResult(OAuthTokenOutcome.Refused)
        : new OAuthTokenResult(OAuthTokenOutcome.Unavailable, Failure: new HttpRequestException(reason));

    private static bool IsInvalidGrant(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                && error.ValueEquals("invalid_grant");
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
