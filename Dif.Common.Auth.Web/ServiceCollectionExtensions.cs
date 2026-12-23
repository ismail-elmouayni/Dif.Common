namespace Dif.Common.Auth.Web;

using System.Globalization;
using System.Security.Claims;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Client.Session;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Web.Session;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the session of a Blazor web application: an encrypted HttpOnly cookie that holds the tokens, the OpenID Connect sign-in, the token
    /// refresh, the client of the account routes and the texts of the screens.
    /// </summary>
    public static IServiceCollection AddAuthWeb(this IServiceCollection services, IConfiguration configuration, Action<AuthWebOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new AuthWebOptions();
        configure(options);
        services.AddSingleton(options);
        services.TryAddSingleton<IAuthTexts>(new AuthTexts(options.Texts));

        services.AddHttpContextAccessor();
        services.AddAuthentication(authentication =>
        {
            authentication.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            authentication.DefaultChallengeScheme = AuthWebDefaults.OidcScheme;
        })
        .AddCookie(ConfigureCookie)
        .AddOpenIdConnect(AuthWebDefaults.OidcScheme, oidc => ConfigureOpenIdConnect(oidc, options, configuration));
        services.AddAuthorization();
        services.AddCascadingAuthenticationState();

        services.AddSingleton(_ => new AuthApiConnection(() => ApiAddress(options, configuration)));
        services.AddSingleton<OidcTokenRefresher>();
        services.AddScoped<CircuitTokenProvider>();
        services.AddScoped<IAuthClient>(provider => new AuthClient(provider.CreateAuthenticatedHttpClient()));

        // A plain client: the bearer handler would call the refresh from the refresh itself.
        services.AddHttpClient(OidcTokenRefresher.TokenClientName, client => client.BaseAddress = ApiAddress(options, configuration));

        services.AddOptions<RecoveryOptions>()
            .Bind(configuration.GetSection(RecoveryOptions.SectionName))
            .Validate(
                recovery => RecoveryOptions.IsValidSignInUrl(recovery.SignInUrl),
                "Recovery:SignInUrl must be a local path starting with '/' or an absolute http(s) URL.")
            .ValidateOnStart();
        return services;
    }

    private static void ConfigureCookie(CookieAuthenticationOptions cookie)
    {
        // The tokens stay in the encrypted ticket and no script can read the cookie.
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Lax;

        // Runs on every request that validates the cookie (circuit negotiation, reloads, new tabs), so the cookie always holds the latest tokens.
        cookie.Events.OnValidatePrincipal = context =>
            CookieTokenRefresh.ValidateAsync(context, context.HttpContext.RequestServices.GetRequiredService<OidcTokenRefresher>());
    }

    private static void ConfigureOpenIdConnect(OpenIdConnectOptions oidc, AuthWebOptions options, IConfiguration configuration)
    {
        oidc.Authority = options.Authority ?? configuration[AuthWebDefaults.AuthorityKey];
        oidc.ClientId = configuration[AuthWebDefaults.ClientIdKey] ?? options.ClientId;
        oidc.ClientSecret = configuration[AuthWebDefaults.ClientSecretKey];
        oidc.ResponseType = "code";
        oidc.UsePkce = true;
        oidc.SaveTokens = true;
        oidc.MapInboundClaims = false; // keep the raw "sub", "email" and "role" claim types
        oidc.TokenValidationParameters.RoleClaimType = "role";
        oidc.TokenValidationParameters.NameClaimType = "email";
        oidc.Scope.Clear();
        foreach (var scope in options.Scopes)
        {
            oidc.Scope.Add(scope);
        }

        // Inside a circuit the principal is the only part of the sign-in that reaches component code, so it also carries the tokens.
        oidc.Events.OnTokenValidated = context =>
        {
            if (context.Principal?.Identity is ClaimsIdentity identity && context.TokenEndpointResponse is { } response)
            {
                var expiresIn = int.TryParse(response.ExpiresIn, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ? seconds : 300;
                identity.AddClaims(CircuitTokenProvider.ToClaims(new AccessTokens(response.AccessToken, response.RefreshToken, DateTimeOffset.UtcNow.AddSeconds(expiresIn))));
            }

            return Task.CompletedTask;
        };
        oidc.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.ClientId = context.Options.ClientId;
            return Task.CompletedTask;
        };
    }

    private static Uri ApiAddress(AuthWebOptions options, IConfiguration configuration) =>
        new(options.Authority ?? configuration[AuthWebDefaults.AuthorityKey]
            ?? throw new InvalidOperationException($"The address of the authorization server is missing: set {nameof(AuthWebOptions)}.{nameof(AuthWebOptions.Authority)} or {AuthWebDefaults.AuthorityKey}."));
}
