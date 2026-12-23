namespace Dif.Common.Auth.Front.Tests.Support;

using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Dif.Common.Auth.Web;
using Dif.Common.Auth.Web.Session;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>Builds the session types over doubles of the token endpoint, the API and the circuit.</summary>
internal static class SessionDoubles
{
    public const string ClientId = "sample-web";
    public static readonly Uri Api = new("http://localhost:5000");

    public static readonly AuthenticationScheme CookieScheme =
        new(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));

    /// <summary>A refresher whose token calls reach <paramref name="tokenEndpoint"/>. Only the scheme of the package has options.</summary>
    public static OidcTokenRefresher Refresher(HttpMessageHandler tokenEndpoint)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(OidcTokenRefresher.TokenClientName))
            .Returns(() => new HttpClient(tokenEndpoint, disposeHandler: false) { BaseAddress = Api });
        var options = new Mock<IOptionsMonitor<OpenIdConnectOptions>>();
        options.Setup(o => o.Get(AuthWebDefaults.OidcScheme)).Returns(new OpenIdConnectOptions { ClientId = ClientId, ClientSecret = "test-secret" });
        return new OidcTokenRefresher(factory.Object, options.Object);
    }

    /// <summary>The handler chain of one circuit.</summary>
    public static BearerHarness Harness(ClaimsPrincipal principal, HttpMessageHandler api, Func<string, HttpResponseMessage> tokenEndpoint)
    {
        var provider = Circuit(principal);
        var refresher = Refresher(new AuthorizationRecorder(request => tokenEndpoint(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult())));
        return new BearerHarness(ApiClient(provider, refresher, api), provider);
    }

    public static HttpClient ApiClient(CircuitTokenProvider provider, OidcTokenRefresher refresher, HttpMessageHandler api) =>
        new(new BearerTokenHandler(provider, refresher) { InnerHandler = api }) { BaseAddress = Api };

    public static CircuitTokenProvider Circuit(ClaimsPrincipal principal) => new(new FixedAuthenticationStateProvider(principal));

    public static ClaimsPrincipal SignedIn(string accessToken, string refreshToken, DateTimeOffset expiresAt) => new(new ClaimsIdentity(
        [
            new Claim("sub", "user-1"),
            new Claim("email", "owner@example.test"),
            new Claim(CircuitTokenProvider.AccessTokenClaim, accessToken),
            new Claim(CircuitTokenProvider.RefreshTokenClaim, refreshToken),
            new Claim(CircuitTokenProvider.ExpiresAtClaim, expiresAt.ToString("o")),
        ],
        authenticationType: "test",
        nameType: "email",
        roleType: "role"));

    public static AuthenticationTicket CookieTicket(string accessToken, string refreshToken, DateTimeOffset expiresAt)
    {
        var properties = new AuthenticationProperties();
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = accessToken },
            new AuthenticationToken { Name = "refresh_token", Value = refreshToken },
        ]);
        return new AuthenticationTicket(SignedIn(accessToken, refreshToken, expiresAt), properties, CookieScheme.Name);
    }

    public static CookieValidatePrincipalContext ValidateContext(AuthenticationTicket ticket, Action? onSignOut = null)
    {
        var auth = new Mock<IAuthenticationService>();
        auth.Setup(a => a.SignOutAsync(It.IsAny<HttpContext>(), It.IsAny<string?>(), It.IsAny<AuthenticationProperties?>()))
            .Callback(() => onSignOut?.Invoke())
            .Returns(Task.CompletedTask);
        var services = new ServiceCollection().AddSingleton(auth.Object).BuildServiceProvider();
        return new CookieValidatePrincipalContext(new DefaultHttpContext { RequestServices = services }, CookieScheme, new CookieAuthenticationOptions(), ticket);
    }

    public static HttpResponseMessage Ok() => new(HttpStatusCode.OK);

    public static HttpResponseMessage Json(HttpStatusCode status, object body) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
    };
}

internal sealed record BearerHarness(HttpClient Client, CircuitTokenProvider Provider);

internal sealed class FixedAuthenticationStateProvider(ClaimsPrincipal principal) : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
}

/// <summary>Records the Authorization header of every request it receives and answers with a canned response.</summary>
internal sealed class AuthorizationRecorder(Func<HttpRequestMessage, HttpResponseMessage>? respond = null) : HttpMessageHandler
{
    public List<string?> Authorizations { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Authorizations.Add(request.Headers.Authorization is { } auth ? $"{auth.Scheme} {auth.Parameter}" : null);
        return Task.FromResult(respond?.Invoke(request) ?? SessionDoubles.Ok());
    }
}

/// <summary>Token endpoint that is down: every call fails like a refused TCP connection.</summary>
internal sealed class UnreachableEndpoint : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new HttpRequestException("Connection refused (localhost:61973)");
}

/// <summary>Refuses connections until <see cref="IsUp"/> is set, then forwards to the real fake endpoint.</summary>
internal sealed class DownThenUpEndpoint(RotatingTokenEndpoint inner) : DelegatingHandler(inner)
{
    public bool IsUp { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        IsUp ? base.SendAsync(request, cancellationToken) : throw new HttpRequestException("Connection refused");
}

/// <summary>Stand-in for /connect/token. Accepts only the most recently issued refresh token (single use, rotated).</summary>
internal sealed class RotatingTokenEndpoint(string validRefreshToken, int expiresIn, int delayMs = 0) : HttpMessageHandler
{
    private string _valid = validRefreshToken;
    private int _issued = 1;

    public List<string> Calls { get; } = [];

    public List<string> Rejected { get; } = [];

    /// <summary>The client identifier of each accepted call.</summary>
    public List<string?> Clients { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (delayMs > 0)
        {
            await Task.Delay(delayMs, cancellationToken);
        }

        var form = System.Web.HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(cancellationToken));
        var presented = form["refresh_token"]!;
        if (presented != _valid)
        {
            Rejected.Add(presented);
            return SessionDoubles.Json(HttpStatusCode.BadRequest, new { error = "invalid_grant" });
        }

        Calls.Add(presented);
        Clients.Add(form["client_id"]);
        _issued++;
        _valid = $"rt-{_issued}";
        return SessionDoubles.Json(HttpStatusCode.OK, new { access_token = $"at-{_issued}", refresh_token = _valid, expires_in = expiresIn });
    }
}
