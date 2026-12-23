namespace Dif.Common.Auth.Web;

/// <summary>The fixed names of the web session. Existing cookies depend on them.</summary>
public static class AuthWebDefaults
{
    /// <summary>The OpenID Connect scheme. Its options also hold the client of the token refresh.</summary>
    public const string OidcScheme = "oidc";

    /// <summary>Starts the sign-in and returns to <c>returnUrl</c> when it is a local path.</summary>
    public const string LoginPath = "/Account/Login";

    /// <summary>Revokes the tokens, removes the cookie and ends the session of the authorization server.</summary>
    public const string LogoutPath = "/Account/Logout";

    /// <summary>Configuration key of the address of the authorization server, used when <see cref="AuthWebOptions.Authority"/> is null.</summary>
    public const string AuthorityKey = "ApiBase";

    /// <summary>Configuration key of the client identifier. It wins over <see cref="AuthWebOptions.ClientId"/>.</summary>
    public const string ClientIdKey = "Authentication:Web:ClientId";

    /// <summary>Configuration key of the client secret. Keep it in a secret store.</summary>
    public const string ClientSecretKey = "Authentication:Web:ClientSecret";
}
