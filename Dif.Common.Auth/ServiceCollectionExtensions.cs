namespace Dif.Common.Auth;

using Dif.Common.Auth.Api;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Domain;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.UseCaseHandling.Extensions;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Validation.AspNetCore;

public static class ServiceCollectionExtensions
{
    private const string _openIdConfigurationPath = ".well-known/openid-configuration";

    /// <summary>The alias of RFC 8414, which OAuth clients that do not know OpenID Connect look for.</summary>
    private const string _authorizationServerMetadataPath = ".well-known/oauth-authorization-server";

    private const string _missingStore =
        "The authentication stores are not registered: call AddEntityFrameworkStores<TContext>() (package Dif.Common.Auth.EntityFrameworkCore) on the result of AddAuthServer.";

    /// <summary>
    /// Registers the accounts, the sign-in page and the authorization server, and makes its access tokens the default authentication scheme.
    /// The host also calls <c>AddEmailing</c>, <c>AddMediatorPipeline</c> (once), <c>AddAntiforgery</c> and a storage extension on the result.
    /// Register the migration of the database before this call: the roles and clients are written at start.
    /// </summary>
    public static AuthBuilder AddAuthServer(this IServiceCollection services, IConfiguration configuration, Action<AuthServerOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);
        var options = new AuthServerOptions();
        configure(options);
        options.Validate();

        services.AddSingleton(options);
        services.AddSingleton(options.Emails);
        services.TryAddSingleton<IAuthTexts>(new AuthTexts(options.Texts));
        services.AddSingleton<SignInPage>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHandlers(typeof(ServiceCollectionExtensions).Assembly);
        services.AddHttpContextAccessor();
        services.TryAddScoped<IAuthCaller, HttpAuthCaller>();
        services.TryAddScoped<ICurrentPrincipalAccessor, HttpAuthCaller>();
        AddPasswordReset(services, configuration);

        var identity = AddAccounts(services, configuration);
        var openIddict = AddAuthorizationServer(services, configuration, options);
        services.AddScoped<IAuthAccountService, AuthAccountService>();
        services.AddHostedService<AuthSeedingService>();
        return new AuthBuilder(services, identity, openIddict);
    }

    private static void AddPasswordReset(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PasswordResetOptions>()
            .Bind(configuration.GetSection("Authentication:PasswordReset"))
            .Validate(
                options => options.TokenLifetimeMinutes is >= PasswordResetOptions.MinimumLifetimeMinutes and <= PasswordResetOptions.MaximumLifetimeMinutes,
                "Authentication:PasswordReset:TokenLifetimeMinutes must be between 5 and 1440.")
            .Validate(options => options.RequestsPerAddressPerHour >= 1, "Authentication:PasswordReset:RequestsPerAddressPerHour must be at least 1.")
            .ValidateOnStart();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<PasswordResetOptions>>().Value);
        services.AddMemoryCache();
        services.AddSingleton<IRecoveryThrottle, RecoveryThrottle>();
    }

    private static IdentityBuilder AddAccounts(IServiceCollection services, IConfiguration configuration)
    {
        // Identity options come from configuration (password, lockout), then the rules a host cannot relax are enforced.
        services.AddOptions<IdentityOptions>().Bind(configuration.GetSection("Identity"));
        services.Configure<IdentityOptions>(options =>
        {
            options.SignIn.RequireConfirmedEmail = true;
            // Reset tokens use their own named provider and lifetime; email-confirmation tokens keep the default provider.
            options.Tokens.PasswordResetTokenProvider = PasswordResetTokenProvider.ProviderName;
        });

        // Replaced by the storage extension. Until then the first use, at start, names the missing call.
        services.AddScoped<IUserStore<AuthUser>>(_ => throw new InvalidOperationException(_missingStore));
        services.AddScoped<IRoleStore<IdentityRole<Guid>>>(_ => throw new InvalidOperationException(_missingStore));

        var identity = services.AddIdentityCore<AuthUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenProvider.ProviderName)
            .AddSignInManager();
        services.AddAuthentication().AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.LoginPath = ConnectEndpoints.LoginPath;
        });
        return identity;
    }

    private static OpenIddictBuilder AddAuthorizationServer(IServiceCollection services, IConfiguration configuration, AuthServerOptions auth)
    {
        // The Identity cookie is used only by the sign-in page; API callers and the default challenge use OpenIddict validation.
        services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        return services.AddOpenIddict()
            .AddServer(options =>
            {
                ConfigureProtocol(options, configuration, auth);
                ConfigureKeys(options, auth.Keys);

                // Authorization is passed through to the minimal endpoint, which attaches the claims (AuthPrincipalFactory).
                options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();

                foreach (var callback in auth.ServerCallbacks)
                {
                    callback(options);
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });
    }

    private static void ConfigureProtocol(OpenIddictServerBuilder options, IConfiguration configuration, AuthServerOptions auth)
    {
        options.SetAuthorizationEndpointUris("connect/authorize")
            .SetEndSessionEndpointUris("connect/logout")
            .SetTokenEndpointUris("connect/token")
            .SetRevocationEndpointUris("connect/revoke")
            .SetConfigurationEndpointUris(_openIdConfigurationPath, _authorizationServerMetadataPath);
        options.AllowAuthorizationCodeFlow()
            .RequireProofKeyForCodeExchange()
            .AllowRefreshTokenFlow();
        // S256 only: a plain challenge would let an intercepted code be redeemed.
        options.Configure(server => server.CodeChallengeMethods.Remove(OpenIddictConstants.CodeChallengeMethods.Plain));
        options.RegisterScopes(
        [
            OpenIddictConstants.Scopes.OpenId,
            OpenIddictConstants.Scopes.Profile,
            OpenIddictConstants.Scopes.Email,
            OpenIddictConstants.Scopes.Roles,
            OpenIddictConstants.Scopes.OfflineAccess,
            .. auth.Scopes,
        ]);
        if (auth.Resources.Count > 0)
        {
            options.RegisterResources([.. auth.Resources]);
        }

        // Rotating, single-use refresh tokens with a bounded lifetime.
        options.SetAccessTokenLifetime(TimeSpan.FromMinutes(configuration.GetValue("Authentication:Tokens:AccessTokenMinutes", 15)))
            .SetRefreshTokenLifetime(TimeSpan.FromDays(configuration.GetValue("Authentication:Tokens:RefreshTokenDays", 14)))
            .SetRefreshTokenReuseLeeway(TimeSpan.Zero);

        // The order puts this check before every handler of the host, which has the default order (0).
        options.AddEventHandler<OpenIddictServerEvents.HandleTokenRequestContext>(builder =>
            builder.UseScopedHandler<RejectInactiveAccountHandler>().SetOrder(RejectInactiveAccountHandler.Order));
    }

    private static void ConfigureKeys(OpenIddictServerBuilder options, AuthServerKeys keys)
    {
        if (keys is { Signing: { } signing, Encryption: { } encryption })
        {
            options.AddSigningCertificate(signing).AddEncryptionCertificate(encryption);
        }
        else
        {
            options.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
        }

        // Access tokens are signed, not encrypted, so any resource server can read the claims. Encryption covers authorization codes and
        // refresh tokens.
        options.DisableAccessTokenEncryption();
    }
}
