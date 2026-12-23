namespace Dif.Common.Auth.Client.Session;

/// <summary>The tokens of one signed-in session: access token, rotating refresh token and expiry of the access token. They are never printed.</summary>
public sealed record AccessTokens(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt)
{
    public override string ToString() => $"AccessTokens {{ AccessToken = <redacted>, RefreshToken = <redacted>, ExpiresAt = {ExpiresAt:O} }}";
}
