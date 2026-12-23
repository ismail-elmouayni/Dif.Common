namespace Dif.Common.Auth;

using Microsoft.Extensions.Configuration;

/// <summary>The client applications of the host, created or aligned at each start.</summary>
public sealed class AuthClients
{
    public const string WebSection = "Authentication:Clients:Web";

    private const string _defaultWebRedirectUri = "https://localhost:5002/signin-oidc";
    private const string _webPostLogoutPath = "/signout-callback-oidc";

    private readonly List<Func<AuthClient>> _clients = [];

    /// <summary>
    /// The server-rendered web application, read from <c>Authentication:Clients:Web</c> (<c>ClientId</c>, <c>RedirectUri</c>,
    /// <c>ClientSecret</c>) when the host starts. The sign-out address is on the same origin as the redirect address.
    /// </summary>
    public AuthClients AddWeb(IConfiguration configuration, string defaultClientId)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultClientId);
        _clients.Add(() =>
        {
            var redirectUri = new Uri(configuration[$"{WebSection}:RedirectUri"] ?? _defaultWebRedirectUri);
            return new AuthClient(
                configuration[$"{WebSection}:ClientId"] ?? defaultClientId,
                redirectUri,
                new Uri(redirectUri, _webPostLogoutPath),
                configuration[$"{WebSection}:ClientSecret"]);
        });
        return this;
    }

    internal IEnumerable<AuthClient> Resolve() => _clients.Select(create => create());
}

/// <summary>A client application. Without a secret it is a public client. A class and not a record, so the secret never reaches a log.</summary>
internal sealed class AuthClient(string clientId, Uri redirectUri, Uri postLogoutRedirectUri, string? secret)
{
    public string ClientId { get; } = clientId;

    public Uri RedirectUri { get; } = redirectUri;

    public Uri PostLogoutRedirectUri { get; } = postLogoutRedirectUri;

    public string? Secret { get; } = secret;
}
