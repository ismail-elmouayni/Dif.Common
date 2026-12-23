namespace Dif.Common.Auth.Api;

using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;
using Dif.Common.Auth.Domain;
using Dif.Common.Emailing.Infrastructure;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

/// <summary>
/// The sign-in page and the OpenIddict authorization endpoint (authorization code + PKCE). These are protocol
/// surface, not mediator use cases. Sign-in failures use one generic message so the response never
/// reveals whether an account exists.
/// </summary>
internal static class ConnectEndpoints
{
    public const string LoginPath = "/Identity/Login";

    public static IEndpointRouteBuilder MapConnectEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LoginPath, (string? returnUrl, IAntiforgery antiforgery, HttpContext http, SignInPage page, AuthEmailOptions emails, IOptions<SmtpEmailOptions> smtpOptions) =>
                Results.Content(
                    page.Render(antiforgery.GetAndStoreTokens(http).RequestToken ?? string.Empty, returnUrl, null, RecoveryUrl(smtpOptions.Value, emails)),
                    "text/html; charset=utf-8"))
            .ExcludeFromDescription();

        app.MapPost(LoginPath, async Task<IResult> (
                HttpContext http,
                IAntiforgery antiforgery,
                SignInManager<AuthUser> signIn,
                UserManager<AuthUser> users,
                SignInPage page,
                IAuthTexts texts,
                AuthEmailOptions emails,
                IOptions<SmtpEmailOptions> smtpOptions) =>
            {
                try
                {
                    await antiforgery.ValidateRequestAsync(http);
                }
                catch (AntiforgeryValidationException)
                {
                    return Results.BadRequest();
                }

                var form = await http.Request.ReadFormAsync();
                var email = form["email"].ToString().Trim();
                var password = form["password"].ToString();
                var returnUrl = form["returnUrl"].ToString();

                var user = await users.FindByEmailAsync(email);
                var result = user is null || user.IsDisabled
                    ? SignInResult.Failed
                    : await signIn.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: true);

                if (!result.Succeeded)
                {
                    return Results.Content(
                        page.Render(antiforgery.GetAndStoreTokens(http).RequestToken ?? string.Empty, returnUrl, texts[AuthTextKeys.SignInRefused], RecoveryUrl(smtpOptions.Value, emails)),
                        "text/html; charset=utf-8",
                        statusCode: StatusCodes.Status200OK);
                }

                return Results.LocalRedirect(IsLocal(returnUrl) ? returnUrl : "/");
            })
            .ExcludeFromDescription();

        app.MapMethods("/connect/logout", [HttpMethods.Get, HttpMethods.Post], async Task<IResult> (HttpContext http) =>
            {
                await http.SignOutAsync(IdentityConstants.ApplicationScheme);
                return Results.SignOut(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
            })
            .ExcludeFromDescription();

        app.MapMethods("/connect/authorize", [HttpMethods.Get, HttpMethods.Post], async Task<IResult> (
                HttpContext http,
                UserManager<AuthUser> users,
                IEnumerable<IAuthorizeStep> steps) =>
            {
                var request = http.GetOpenIddictServerRequest()
                    ?? throw new InvalidOperationException("The OpenIddict request could not be resolved.");

                // No Identity session yet: challenge the Identity cookie, which redirects to the login page and returns here.
                var session = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
                if (!session.Succeeded || session.Principal is null)
                {
                    return Results.Challenge(authenticationSchemes: [IdentityConstants.ApplicationScheme]);
                }

                var user = await users.GetUserAsync(session.Principal);
                if (user is null || user.IsDisabled || await users.IsLockedOutAsync(user))
                {
                    return Results.Forbid(
                        authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme],
                        properties: new AuthenticationProperties(new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.AccessDenied,
                        }));
                }

                // The host may take over a request, for example to ask for a consent. The account was checked first, so a step never sees a disabled one.
                var context = new AuthorizeContext(http, request, user);
                foreach (var step in steps)
                {
                    if (await step.TryHandleAsync(context) is { } answer)
                    {
                        return answer;
                    }
                }

                var principal = await AuthPrincipalFactory.CreateAsync(users, user, request.GetScopes());
                return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            })
            .ExcludeFromDescription();

        return app;
    }

    private static bool IsLocal(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal);

    // The forgot-password link targets the Web recovery page of the configured public base URL; no link when it is not configured.
    private static string? RecoveryUrl(SmtpEmailOptions options, AuthEmailOptions emails) =>
        string.IsNullOrWhiteSpace(options.PublicBaseUrl) ? null : options.PublicBaseUrl.TrimEnd('/') + emails.PasswordResetPath;
}
