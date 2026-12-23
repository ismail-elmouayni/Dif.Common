namespace Dif.Common.Auth.Front.Tests.Client;

using System.Net;
using Dif.Common.Auth.Client.Session;
using Dif.Common.Auth.Front.Tests.Support;
using Microsoft.Extensions.Time.Testing;

/// <summary>What each answer of the token endpoint means for the session, under both policies.</summary>
public sealed class OAuthTokenClientTests
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Theory]
    [InlineData(RefreshPolicy.AnyRefusal, 400, """{"error":"invalid_grant"}""", OAuthTokenOutcome.Refused)]
    [InlineData(RefreshPolicy.AnyRefusal, 401, """{"error":"invalid_client"}""", OAuthTokenOutcome.Refused)]
    [InlineData(RefreshPolicy.AnyRefusal, 503, "down", OAuthTokenOutcome.Refused)]
    [InlineData(RefreshPolicy.AnyRefusal, 200, "{}", OAuthTokenOutcome.Refused)]
    [InlineData(RefreshPolicy.InvalidGrantOnly, 400, """{"error":"invalid_grant"}""", OAuthTokenOutcome.Refused)]
    [InlineData(RefreshPolicy.InvalidGrantOnly, 401, """{"error":"invalid_client"}""", OAuthTokenOutcome.Unavailable)]
    [InlineData(RefreshPolicy.InvalidGrantOnly, 503, "down", OAuthTokenOutcome.Unavailable)]
    [InlineData(RefreshPolicy.InvalidGrantOnly, 200, "{}", OAuthTokenOutcome.Unavailable)]
    public async Task RefreshAsync_WhenNoTokensAreReturned_ShouldFollowThePolicy(RefreshPolicy policy, int status, string body, OAuthTokenOutcome expected)
    {
        var result = await RefreshAsync(policy, _ => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) });

        Assert.Multiple(
            () => Assert.Equal(expected, result.Outcome),
            () => Assert.Null(result.Tokens),
            () => Assert.Equal(expected == OAuthTokenOutcome.Unavailable, result.Failure is HttpRequestException));
    }

    [Theory]
    [InlineData("""{"access_token":"at-2","refresh_token":"rt-2","expires_in":60}""", "rt-2", 60)]
    [InlineData("""{"access_token":"at-2"}""", "rt-1", 300)]
    public async Task RefreshAsync_WhenTokensAreReturned_ShouldReadThem(string body, string refreshToken, int lifetimeSeconds)
    {
        var result = await RefreshAsync(RefreshPolicy.AnyRefusal, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

        Assert.Equal(new OAuthTokenResult(OAuthTokenOutcome.Refreshed, new AccessTokens("at-2", refreshToken, _now.AddSeconds(lifetimeSeconds))), result);
    }

    [Theory]
    [InlineData(RefreshPolicy.AnyRefusal)]
    [InlineData(RefreshPolicy.InvalidGrantOnly)]
    public async Task RefreshAsync_WhenTheServerCannotBeReached_ShouldBeUnavailable(RefreshPolicy policy)
    {
        var result = await RefreshAsync(policy, _ => throw new HttpRequestException("refused"));

        Assert.Equal(OAuthTokenOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public void ToString_WhenTypeHoldsASecret_ShouldNotPrintIt()
    {
        var tokens = new AccessTokens("at-secret", "rt-secret", _now);
        var printed = $"{tokens} {new OAuthTokenResult(OAuthTokenOutcome.Refreshed, tokens)} {new OAuthClientCredentials("sample", "client-secret")}";

        Assert.DoesNotMatch("at-secret|rt-secret|client-secret", printed);
    }

    private static Task<OAuthTokenResult> RefreshAsync(RefreshPolicy policy, Func<HttpRequestMessage, HttpResponseMessage> answer) =>
        new OAuthTokenClient(policy, new FakeTimeProvider(_now)).RefreshAsync(
            new HttpClient(new AuthorizationRecorder(answer)) { BaseAddress = SessionDoubles.Api },
            new OAuthClientCredentials("sample", "client-secret"),
            "rt-1");
}
