namespace Dif.Common.Auth.Tests.Protocol;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dif.Common.Auth.TestHost;
using Dif.Common.Auth.Tests.Flows;

/// <summary>
/// The condition of any per-device sign-out: a sign-in carries an authorization of its own, every token of that sign-in keeps it, and
/// another sign-in of the same account has a different one.
/// </summary>
[Collection(AuthenticationCollection.Name)]
public class SessionIdentityTests(AuthenticationFixture fixture)
{
    private const string _authorizationClaim = "oi_au_id";

    [Fact]
    public async Task SignIn_WhenCompleted_ShouldCarryOneAuthorizationThatSurvivesRefreshes()
    {
        // Arrange
        var email = await RegisterAsync();

        // Act
        var signedIn = await fixture.SignInAsync(email);
        var refreshed = await RefreshAsync(signedIn.RefreshToken);
        var refreshedAgain = await RefreshAsync(refreshed.RefreshToken);
        var caller = await CallerAsync(refreshedAgain.AccessToken);

        // Assert
        var authorization = AuthorizationOf(signedIn);
        Assert.Multiple(
            () => Assert.False(string.IsNullOrWhiteSpace(authorization)),
            () => Assert.Equal(authorization, AuthorizationOf(refreshed)),
            () => Assert.Equal(authorization, AuthorizationOf(refreshedAgain)),
            () => Assert.Equal(authorization, caller.AuthorizationId));
    }

    [Fact]
    public async Task SignIn_WhenSameAccountSignsInTwice_ShouldCarryDifferentAuthorizations()
    {
        // Arrange
        var email = await RegisterAsync();

        // Act
        var first = await fixture.SignInAsync(email);
        var second = await fixture.SignInAsync(email);
        var firstRefreshed = await RefreshAsync(first.RefreshToken);

        // Assert
        Assert.Multiple(
            () => Assert.NotEqual(AuthorizationOf(first), AuthorizationOf(second)),
            () => Assert.Equal(AuthorizationOf(first), AuthorizationOf(firstRefreshed)));
    }

    /// <summary>The same browser keeps its sign-in cookie: a second authorization request must not reuse the first authorization.</summary>
    [Fact]
    public async Task SignIn_WhenSameBrowserAuthorizesTwice_ShouldCarryDifferentAuthorizations()
    {
        // Arrange
        var email = await RegisterAsync();
        using var browser = fixture.CreateBrowser();
        var (firstCode, firstVerifier) = await AuthenticationFixture.AuthorizeAsync(browser, email);
        var first = await TokensAsync(await AuthenticationFixture.ExchangeCodeAsync(browser, firstCode, firstVerifier));

        // Act
        var verifier = new string('v', 43);
        var challenge = AuthenticationFixture.Base64Url(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(verifier)));
        var callback = await browser.GetAsync(AuthenticationFixture.AuthorizationUri().Replace(new string('A', 43), challenge, StringComparison.Ordinal));
        var code = System.Web.HttpUtility.ParseQueryString(callback.Headers.Location!.Query)["code"]!;
        var second = await TokensAsync(await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier));

        // Assert
        Assert.Multiple(
            () => Assert.False(string.IsNullOrWhiteSpace(AuthorizationOf(second))),
            () => Assert.NotEqual(AuthorizationOf(first), AuthorizationOf(second)));
    }

    private static string? AuthorizationOf(AuthenticationFixture.TokenResponse tokens) =>
        AuthenticationFixture.ReadPayload(tokens.AccessToken).TryGetProperty(_authorizationClaim, out var claim) ? claim.GetString() : null;

    private static async Task<AuthenticationFixture.TokenResponse> TokensAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new AuthenticationFixture.TokenResponse(
            document.RootElement.GetProperty("access_token").GetString()!,
            document.RootElement.GetProperty("refresh_token").GetString()!);
    }

    private async Task<string> RegisterAsync()
    {
        var email = $"session-{Guid.NewGuid():N}@example.test";
        using var client = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        return email;
    }

    private async Task<AuthenticationFixture.TokenResponse> RefreshAsync(string refreshToken)
    {
        using var client = fixture.CreateBrowser();
        return await TokensAsync(await AuthenticationFixture.RefreshAsync(client, refreshToken));
    }

    private async Task<SampleCaller> CallerAsync(string accessToken)
    {
        using var client = fixture.CreateBrowser();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return (await client.GetFromJsonAsync<SampleCaller>("/sample/caller"))!;
    }
}
