namespace Dif.Common.Auth.Client.Session;

public enum OAuthTokenOutcome
{
    /// <summary>The server returned new tokens. The presented refresh token is consumed.</summary>
    Refreshed,

    /// <summary>The server refused the refresh token: the session is over.</summary>
    Refused,

    /// <summary>No usable answer: the refresh token was not refused and the session is kept.</summary>
    Unavailable,
}

/// <summary>The result of one refresh. <see cref="Tokens"/> is set when refreshed, <see cref="Failure"/> when unavailable.</summary>
public sealed record OAuthTokenResult(OAuthTokenOutcome Outcome, AccessTokens? Tokens = null, Exception? Failure = null);

/// <summary>The client a refresh is made for. The secret is null for a public client and is never printed.</summary>
public sealed record OAuthClientCredentials(string ClientId, string? ClientSecret = null)
{
    public override string ToString() => $"OAuthClientCredentials {{ ClientId = {ClientId}, ClientSecret = <redacted> }}";
}
