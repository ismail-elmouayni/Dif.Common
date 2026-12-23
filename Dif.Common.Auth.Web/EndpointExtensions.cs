namespace Dif.Common.Auth.Web;

using System.Globalization;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Client.Session;
using Dif.Common.Auth.Web.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public static partial class EndpointExtensions
{
    /// <summary>
    /// Sends no referrer from the password reset pages: their address holds a one-time token. Place it before the static files and the routes.
    /// </summary>
    public static IApplicationBuilder UseAuthWeb(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var recoveryPath = app.ApplicationServices.GetRequiredService<AuthWebOptions>().PasswordResetPath;
        return app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(recoveryPath, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
            }

            return next(context);
        });
    }

    /// <summary>
    /// Maps the sign-in and the sign-out. Both are full browser navigations, outside the Blazor router. The sign-out accepts GET because a
    /// layout links to it.
    /// </summary>
    public static IEndpointRouteBuilder MapAuthWeb(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGet(AuthWebDefaults.LoginPath, (string? returnUrl) => Results.Challenge(
            new AuthenticationProperties { RedirectUri = SafeLocalUrl(returnUrl) },
            [AuthWebDefaults.OidcScheme]));
        endpoints.MapMethods(AuthWebDefaults.LogoutPath, ["GET", "POST"], SignOutAsync);
        return endpoints;
    }

    private static async Task<IResult> SignOutAsync(HttpContext http, IAuthClient client, CircuitTokenProvider tokens, ILoggerFactory loggers, CancellationToken ct)
    {
        await SeedTokensAsync(http, tokens);

        // Revoke the tokens before removing the cookie. A failure never keeps the user signed in here.
        var logger = loggers.CreateLogger(typeof(EndpointExtensions));
        try
        {
            var result = await client.SignOutAsync(ct);
            if (!result.IsSuccess)
            {
                LogRevocationFailure(logger, (int)result.StatusCode);
            }
        }
        catch (HttpRequestException exception)
        {
            LogRevocationUnavailable(logger, exception);
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            LogRevocationUnavailable(logger, exception);
        }

        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [AuthWebDefaults.OidcScheme]);
    }

    /// <summary>The sign-out runs in a request, so the tokens come from the ticket of the cookie.</summary>
    private static async Task SeedTokensAsync(HttpContext http, CircuitTokenProvider tokens)
    {
        var accessToken = await http.GetTokenAsync("access_token");
        if (accessToken is not null
            && DateTimeOffset.TryParse(await http.GetTokenAsync("expires_at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiresAt))
        {
            tokens.Set(new AccessTokens(accessToken, await http.GetTokenAsync("refresh_token"), expiresAt));
        }
    }

    /// <summary>Accepts only a local path, so a crafted address cannot send the user to another site after the sign-in.</summary>
    private static string SafeLocalUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? returnUrl
            : "/";

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token revocation during sign-out failed with status {StatusCode}.")]
    private static partial void LogRevocationFailure(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token revocation during sign-out could not reach the API.")]
    private static partial void LogRevocationUnavailable(ILogger logger, Exception exception);
}
