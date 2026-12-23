namespace Dif.Common.Auth.Front.Tests.Session;

using System.Net;
using System.Security.Claims;
using Dif.Common.Auth.Front.Tests.Support;
using FluentAssertions;
using static Dif.Common.Auth.Front.Tests.Support.SessionDoubles;

/// <summary>
/// Proves that the bearer token reaches API calls made inside a Blazor circuit, long after the HTTP request that
/// started it. No <c>HttpContext</c> or <c>IHttpContextAccessor</c> exists anywhere in these tests: tokens reach the
/// handler only through the circuit's authentication state, and refreshed tokens are written back to the same provider.
/// </summary>
public class BearerTokenHandlerTests
{
    private const string _accessTokenV1 = "access-v1";
    private const string _refreshTokenV1 = "refresh-v1";

    [Fact]
    public async Task SignIn_PopulatesCircuitProvider_AndLaterRequestCarriesBearer()
    {
        // Arrange: the sign-in result as the circuit's principal sees it (tokens added by OnTokenValidated).
        var principal = SignedIn(_accessTokenV1, _refreshTokenV1, DateTimeOffset.UtcNow.AddMinutes(10));
        var inner = new AuthorizationRecorder();
        var harness = Harness(principal, inner, tokenEndpoint: _ => throw new InvalidOperationException("no refresh expected"));

        // Act: first component call, then a later one (no HTTP request is in flight for either).
        await harness.Client.GetAsync("/companies");
        await Task.Delay(10);
        await harness.Client.GetAsync("/companies");

        // Assert
        inner.Authorizations.Should().HaveCount(2);
        inner.Authorizations.Should().OnlyContain(auth => auth == $"Bearer {_accessTokenV1}");
    }

    [Fact]
    public async Task AnonymousCircuit_ForwardsRequestWithoutBearer()
    {
        // Arrange
        var inner = new AuthorizationRecorder();
        var harness = Harness(new ClaimsPrincipal(new ClaimsIdentity()), inner, tokenEndpoint: _ => Ok());

        // Act
        await harness.Client.GetAsync("/ping");

        // Assert
        inner.Authorizations.Should().ContainSingle().Which.Should().BeNull();
    }

    [Fact]
    public async Task NearExpiryToken_RefreshesOnce_WritesRotatedTokensBack_AndForwardsNewBearer()
    {
        // Arrange: access token expires in 10 seconds, inside the 60-second buffer.
        var principal = SignedIn(_accessTokenV1, _refreshTokenV1, DateTimeOffset.UtcNow.AddSeconds(10));
        var inner = new AuthorizationRecorder();
        var tokenCalls = new List<string>();
        var harness = Harness(principal, inner, tokenEndpoint: body =>
        {
            tokenCalls.Add(body);
            return Json(HttpStatusCode.OK, new { access_token = "access-v2", refresh_token = "refresh-v2", expires_in = 300 });
        });

        // Act
        await harness.Client.GetAsync("/companies");
        await harness.Client.GetAsync("/companies"); // second call must not refresh again

        // Assert: exactly one refresh, using the original refresh token, and the new bearer is forwarded.
        tokenCalls.Should().ContainSingle();
        tokenCalls[0].Should().Contain("grant_type=refresh_token").And.Contain($"refresh_token={_refreshTokenV1}");
        tokenCalls[0].Should().Contain("client_id=sample-web");
        inner.Authorizations.Should().Equal("Bearer access-v2", "Bearer access-v2");

        var stored = await harness.Provider.GetAsync();
        stored!.AccessToken.Should().Be("access-v2");
        stored.RefreshToken.Should().Be("refresh-v2");
        stored.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow.AddMinutes(4));
    }

    [Fact]
    public async Task RejectedRefreshToken_Returns401_AndNeverForwardsStaleBearer()
    {
        // Arrange: expired access token and a refresh token the server rejects (invalid_grant).
        var principal = SignedIn(_accessTokenV1, _refreshTokenV1, DateTimeOffset.UtcNow.AddSeconds(-5));
        var inner = new AuthorizationRecorder();
        var harness = Harness(principal, inner, tokenEndpoint: _ =>
            Json(HttpStatusCode.BadRequest, new { error = "invalid_grant" }));

        // Act
        var response = await harness.Client.GetAsync("/companies");

        // Assert: synthesized 401, and the inner pipeline (which would send the stale token) was never reached.
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        inner.Authorizations.Should().BeEmpty();
    }
}
