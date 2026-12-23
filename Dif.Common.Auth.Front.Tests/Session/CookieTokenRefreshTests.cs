namespace Dif.Common.Auth.Front.Tests.Session;

using System.Net;
using Dif.Common.Auth.Client.Session;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Session;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using static Dif.Common.Auth.Front.Tests.Support.SessionDoubles;

/// <summary>
/// Cookie OnValidatePrincipal refresh (the cross-circuit fix): a near-expiry cookie is refreshed once, the re-issued cookie
/// carries the rotated tokens, and a later "new circuit" built from that cookie can refresh again. The fake token endpoint
/// enforces single-use rotation, so a cookie left holding an already-rotated refresh token fails exactly as in production.
/// </summary>
public class CookieTokenRefreshTests
{
    [Fact]
    public async Task NearExpiryCookie_RefreshesAndReissuesPrincipalWithRotatedTokens()
    {
        // Arrange: access token expires in 10 seconds (inside the 60-second buffer); the endpoint will accept rt-1 once.
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 30);
        var refresher = Refresher(endpoint);
        var ticket = CookieTicket(accessToken: "at-1", refreshToken: "rt-1", expiresAt: DateTimeOffset.UtcNow.AddSeconds(10));
        var context = ValidateContext(ticket);

        // Act
        await CookieTokenRefresh.ValidateAsync(context, refresher);

        // Assert: refreshed exactly once, cookie marked for renewal, principal re-issued with the new tokens.
        endpoint.Calls.Should().Equal("rt-1");
        context.ShouldRenew.Should().BeTrue();
        context.Principal.Should().NotBeNull();
        var reissued = CircuitTokenProvider.FromPrincipal(context.Principal!);
        reissued!.AccessToken.Should().Be("at-2");
        reissued.RefreshToken.Should().Be("rt-2");
        context.Properties!.GetTokenValue("refresh_token").Should().Be("rt-2"); // SaveTokens copy read by logout
        context.Principal!.FindFirst("email")?.Value.Should().Be("owner@example.test"); // non-token claims kept
    }

    [Fact]
    public async Task NewCircuitFromReissuedCookie_CanRefreshAgainWithRotatedToken()
    {
        // Arrange: first request refreshes rt-1 -> rt-2 (expires_in 30, so rt-2's access token is near expiry too).
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 30);
        var refresher = Refresher(endpoint);
        var firstRequest = ValidateContext(CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)));
        await CookieTokenRefresh.ValidateAsync(firstRequest, refresher);

        // Act: the browser reloads; the re-issued cookie is what the new circuit's request validates.
        var reissuedTicket = new AuthenticationTicket(firstRequest.Principal!, firstRequest.Properties, CookieScheme.Name);
        var newCircuitRequest = ValidateContext(reissuedTicket);
        await CookieTokenRefresh.ValidateAsync(newCircuitRequest, refresher);

        // Assert: the second refresh used rt-2 (the rotated value), and succeeded; the cookie now holds rt-3.
        endpoint.Calls.Should().Equal("rt-1", "rt-2");
        endpoint.Rejected.Should().BeEmpty();
        newCircuitRequest.Principal.Should().NotBeNull();
        newCircuitRequest.ShouldRenew.Should().BeTrue();
        CircuitTokenProvider.FromPrincipal(newCircuitRequest.Principal!)!.RefreshToken.Should().Be("rt-3");

        // The circuit's provider, seeded from that same principal, holds the latest access token too.
        var circuit = Circuit(newCircuitRequest.Principal!);
        (await circuit.GetAsync())!.AccessToken.Should().Be("at-3");
    }

    [Fact]
    public async Task StaleCookieHoldingAlreadyRotatedToken_IsRejectedAndSignedOut()
    {
        // Arrange: the endpoint has already rotated rt-1 to rt-2 (as an earlier circuit did); the cookie still says rt-1.
        var endpoint = new RotatingTokenEndpoint("rt-2", expiresIn: 300);
        var signOutCalls = 0;
        var context = ValidateContext(
            CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)),
            onSignOut: () => signOutCalls++);

        // Act
        await CookieTokenRefresh.ValidateAsync(context, Refresher(endpoint));

        // Assert: refresh rejected, principal dropped, cookie signed out (user signs in again).
        endpoint.Rejected.Should().Equal("rt-1");
        context.Principal.Should().BeNull();
        signOutCalls.Should().Be(1);
    }

    [Fact]
    public async Task FreshCookie_IsLeftUntouched()
    {
        // Arrange: well outside the buffer, so no token call may happen.
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300);
        var context = ValidateContext(CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddMinutes(10)));

        // Act
        await CookieTokenRefresh.ValidateAsync(context, Refresher(endpoint));

        // Assert
        endpoint.Calls.Should().BeEmpty();
        context.ShouldRenew.Should().BeFalse();
    }

    [Fact]
    public async Task ConcurrentCookieAndCircuitRefresh_ShareOneRotation_AndNeitherSignsOut()
    {
        // Arrange: both consumers hold rt-1 and are near expiry. The token endpoint is slow so the two overlap for real.
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300, delayMs: 200);
        var refresher = Refresher(endpoint);
        var signOuts = 0;
        var cookieRequest = ValidateContext(
            CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)),
            onSignOut: () => signOuts++);
        var circuitTokens = Circuit(cookieRequest.Principal!);
        circuitTokens.Set(new AccessTokens("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)));
        var inner = new AuthorizationRecorder();
        var client = ApiClient(circuitTokens, refresher, inner);

        // Act: a page reload (cookie path) and a live circuit call (handler path) land in the same window.
        var cookieRefresh = CookieTokenRefresh.ValidateAsync(cookieRequest, refresher);
        var circuitCall = client.GetAsync("/companies");
        await Task.WhenAll(cookieRefresh, circuitCall);

        // Assert: one rotation reached the server, neither consumer lost the session, both use the rotated tokens.
        endpoint.Calls.Should().ContainSingle("both consumers must share one rotation of rt-1");
        endpoint.Rejected.Should().BeEmpty("the loser must not present the already-rotated token");
        signOuts.Should().Be(0);
        cookieRequest.Principal.Should().NotBeNull();
        CircuitTokenProvider.FromPrincipal(cookieRequest.Principal!)!.RefreshToken.Should().Be("rt-2");
        (await circuitCall).StatusCode.Should().Be(HttpStatusCode.OK);
        inner.Authorizations.Should().Equal("Bearer at-2");
    }

    [Fact]
    public async Task StaleCookieArrivingAfterRotation_CooperatesWithTheEarlierRotation()
    {
        // Arrange: a circuit has already rotated rt-1 to rt-2; a reload then validates the cookie that still holds rt-1.
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300);
        var refresher = Refresher(endpoint);
        await refresher.TryRefreshAsync("rt-1");
        var staleCookie = ValidateContext(CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)));

        // Act
        await CookieTokenRefresh.ValidateAsync(staleCookie, refresher);

        // Assert: no second call to the server, no sign-out, and the cookie picks up the rotated pair.
        endpoint.Calls.Should().ContainSingle();
        endpoint.Rejected.Should().BeEmpty();
        staleCookie.Principal.Should().NotBeNull();
        staleCookie.ShouldRenew.Should().BeTrue();
        CircuitTokenProvider.FromPrincipal(staleCookie.Principal!)!.RefreshToken.Should().Be("rt-2");
    }

    [Fact]
    public async Task NearExpiryCookie_WhenTheApiIsUnreachable_KeepsTheSessionAndDoesNotThrow()
    {
        // Arrange: the API (token endpoint) refuses the connection, as when it is not started.
        var signOuts = 0;
        var context = ValidateContext(
            CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)),
            onSignOut: () => signOuts++);
        var refresher = Refresher(new UnreachableEndpoint());

        // Act
        var act = () => CookieTokenRefresh.ValidateAsync(context, refresher);

        // Assert: no crash, no sign-out, the cookie is left as it was so the next request can retry.
        await act.Should().NotThrowAsync();
        signOuts.Should().Be(0);
        context.Principal.Should().NotBeNull();
        context.ShouldRenew.Should().BeFalse();
        CircuitTokenProvider.FromPrincipal(context.Principal!)!.RefreshToken.Should().Be("rt-1");
    }

    [Fact]
    public async Task RefreshAfterTheApiComesUp_IsNotBlockedByTheEarlierConnectionFailure()
    {
        // Arrange: the Web starts before the API. The first refresh hits a refused connection; the API is up for the second.
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300);
        var flaky = new DownThenUpEndpoint(endpoint);
        var refresher = Refresher(flaky);

        // Act
        var whileDown = ValidateContext(CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)));
        await CookieTokenRefresh.ValidateAsync(whileDown, refresher);
        flaky.IsUp = true;
        var onceUp = ValidateContext(CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10)));
        await CookieTokenRefresh.ValidateAsync(onceUp, refresher);

        // Assert: the failure was not replayed from cache; the second request really refreshed.
        endpoint.Calls.Should().Equal("rt-1");
        onceUp.ShouldRenew.Should().BeTrue();
        CircuitTokenProvider.FromPrincipal(onceUp.Principal!)!.RefreshToken.Should().Be("rt-2");
    }
}
