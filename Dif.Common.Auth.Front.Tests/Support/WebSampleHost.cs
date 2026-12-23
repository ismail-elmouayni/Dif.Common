namespace Dif.Common.Auth.Front.Tests.Support;

using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using System.Web;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.TestHost;
using Dif.Common.Auth.Web;
using Dif.Common.Auth.Web.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

/// <summary>
/// Runs the web sample with the registration of the package, options included. Only the network is replaced: the discovery document, the token
/// endpoint and the account routes.
/// </summary>
public sealed class WebSampleHost : IAsyncDisposable
{
    public const string AuthorityUri = "https://api.test";
    public const string CookieName = ".AspNetCore.Cookies";

    private readonly WebApplication _app;
    private readonly RecordingLoggerProvider _logs = new();

    private WebSampleHost(HttpMessageHandler tokenEndpoint)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(WebSample).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.WebHost.UseTestServer();
        builder.Configuration[AuthWebDefaults.AuthorityKey] = AuthorityUri;
        builder.Logging.ClearProviders().AddProvider(_logs).SetMinimumLevel(LogLevel.Trace);
        builder.Services.AddHttpClient(OidcTokenRefresher.TokenClientName).ConfigurePrimaryHttpMessageHandler(() => tokenEndpoint).SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        builder.Services.PostConfigure<OpenIdConnectOptions>(AuthWebDefaults.OidcScheme, options =>
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(new OpenIdConnectConfiguration
            {
                Issuer = AuthorityUri + "/",
                AuthorizationEndpoint = AuthorityUri + "/connect/authorize",
                EndSessionEndpoint = AuthorityUri + "/connect/logout",
                TokenEndpoint = AuthorityUri + "/connect/token",
            }));
        _app = WebSample.Build(builder, services => services.Replace(ServiceDescriptor.Singleton(Api.Object)));
    }

    /// <summary>The account routes.</summary>
    public Mock<IAuthClient> Api { get; } = new();

    public IServiceProvider Services => _app.Services;

    /// <summary>Everything the host wrote to its logs, exceptions and scopes included.</summary>
    public string Logs => string.Join('\n', _logs.Lines);

    internal static async Task<WebSampleHost> StartAsync(HttpMessageHandler? tokenEndpoint = null)
    {
        var host = new WebSampleHost(tokenEndpoint ?? new UnreachableEndpoint());
        await host._app.StartAsync();
        return host;
    }

    /// <summary>A browser: it keeps the cookies and does not follow redirects.</summary>
    public HttpClient Browser() => new(new CookieContainerHandler { InnerHandler = _app.GetTestServer().CreateHandler() }) { BaseAddress = new Uri("https://localhost") };

    /// <summary>A browser that sends the session cookie of <paramref name="ticket"/>, whatever the host answers.</summary>
    public HttpClient SignedInBrowser(AuthenticationTicket ticket)
    {
        // A real sign-in writes both dates; the cookie is renewed only when they are present.
        ticket.Properties.IssuedUtc = DateTimeOffset.UtcNow;
        ticket.Properties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14);
        var cookie = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).TicketDataFormat.Protect(ticket);
        var browser = new HttpClient(_app.GetTestServer().CreateHandler()) { BaseAddress = new Uri("https://localhost") };
        browser.DefaultRequestHeaders.Add("Cookie", $"{CookieName}={cookie}");
        return browser;
    }

    /// <summary>The ticket of a session whose access token is valid, as the sign-out reads it.</summary>
    public static AuthenticationTicket FreshTicket()
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
        var ticket = SessionDoubles.CookieTicket("at-1", "rt-1", expiresAt);
        ticket.Properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = "at-1" },
            new AuthenticationToken { Name = "refresh_token", Value = "rt-1" },
            new AuthenticationToken { Name = "id_token", Value = "id-token-1" },
            new AuthenticationToken { Name = "expires_at", Value = expiresAt.ToString("o") },
        ]);
        return ticket;
    }

    /// <summary>Answers the revocation of the tokens; null is a timeout.</summary>
    public void AnswerSignOut(HttpStatusCode? status)
    {
        var call = Api.Setup(client => client.SignOutAsync(It.IsAny<CancellationToken>()));
        if (status is { } answered)
        {
            call.ReturnsAsync(new AuthResult(answered, null, new Dictionary<string, string[]>()));
        }
        else
        {
            call.ThrowsAsync(new TaskCanceledException("API timeout"));
        }
    }

    /// <summary>The address the sign-in returns to, read from the protected state of the redirect.</summary>
    public string? ReturnAddress(HttpResponseMessage challenge)
    {
        var state = HttpUtility.ParseQueryString(challenge.Headers.Location!.Query)["state"];
        return Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(AuthWebDefaults.OidcScheme).StateDataFormat.Unprotect(state)?.RedirectUri;
    }

    public static IReadOnlyList<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies.ToList() : [];

    public static IReadOnlyList<string> SessionCookies(HttpResponseMessage response) =>
        SetCookies(response).Where(cookie => cookie.StartsWith(CookieName, StringComparison.Ordinal)).ToList();

    public static bool RemovesTheSession(string setCookie) =>
        setCookie.StartsWith(CookieName + "=;", StringComparison.Ordinal) && setCookie.Contains("expires=", StringComparison.OrdinalIgnoreCase);

    /// <summary>Opens the registration page and posts its form, as a browser without scripts does.</summary>
    public async Task<HttpResponseMessage> PostRegistrationAsync(string email, string password)
    {
        using var browser = Browser();
        var html = await browser.GetStringAsync("/register");
        var antiforgery = Regex.Match(html, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "register",
            ["__RequestVerificationToken"] = antiforgery,
            ["Form.Email"] = email,
            ["Form.Password"] = password,
        });
        return await browser.PostAsync("/register", form);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> _lines = new();

        public IReadOnlyCollection<string> Lines => _lines;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            _lines.Enqueue(state.ToString() ?? string.Empty);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _lines.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
