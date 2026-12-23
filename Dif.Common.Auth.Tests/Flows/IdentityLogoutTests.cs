namespace Dif.Common.Auth.Tests.Flows;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using OpenIddict.Abstractions;

[Collection(AuthenticationCollection.Name)]
public sealed class IdentityLogoutTests(AuthenticationFixture fixture)
{
    [Fact]
    public async Task SeedWebClient_WhenAlreadyRegistered_ShouldAddLogoutConfiguration()
    {
        // Act
        var client = await fixture.ReseedWebClientWithoutLogoutAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Contains(OpenIddictConstants.Permissions.Endpoints.EndSession, client.Permissions),
            () => Assert.Contains(OpenIddictConstants.Permissions.Scopes.Profile, client.Permissions),
            () => Assert.Contains(new Uri("https://localhost:5002/signout-callback-oidc"), client.PostLogoutRedirectUris),
            () => Assert.Contains(new Uri(AuthenticationFixture.RedirectUri), client.RedirectUris));
    }

    [Fact]
    public async Task Logout_WhenIdentitySessionExists_ShouldRequireCredentialsOnNextAuthorization()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var email = $"person-{Guid.NewGuid():N}@example.test";
        await fixture.RegisterConfirmedAccountAsync(browser, email);
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(browser, email);
        var exchange = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);
        exchange.EnsureSuccessStatusCode();
        using var tokens = JsonDocument.Parse(await exchange.Content.ReadAsStringAsync());
        var accessToken = tokens.RootElement.GetProperty("access_token").GetString();
        var idToken = tokens.RootElement.GetProperty("id_token").GetString();
        Assert.NotNull(idToken);
        using var api = fixture.CreateBrowser();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var authorizeUri = AuthenticationFixture.AuthorizationUri();
        var before = await browser.GetAsync(authorizeUri);

        // Act
        var revocation = await api.PostAsync("/auth/sign-out", content: null);
        var logoutUri = AuthenticationFixture.LogoutUri("https://localhost:5002/signout-callback-oidc")
            + "&id_token_hint=" + Uri.EscapeDataString(idToken);
        var logout = await browser.GetAsync(logoutUri);
        var after = await browser.GetAsync(authorizeUri);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, before.StatusCode),
            () => Assert.StartsWith(AuthenticationFixture.RedirectUri, before.Headers.Location?.ToString()),
            () => Assert.True(revocation.IsSuccessStatusCode),
            () => Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode),
            () => Assert.Equal("https://localhost:5002/signout-callback-oidc", logout.Headers.Location?.ToString()),
            () => Assert.Equal(HttpStatusCode.Redirect, after.StatusCode),
            () => Assert.Equal("/Identity/Login", after.Headers.Location?.AbsolutePath));
    }

    [Fact]
    public async Task Logout_WhenRedirectUriIsNotRegistered_ShouldRejectRequest()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var email = $"person-{Guid.NewGuid():N}@example.test";
        await fixture.RegisterConfirmedAccountAsync(browser, email);
        await AuthenticationFixture.AuthorizeAsync(browser, email);

        // Act
        var response = await browser.GetAsync(AuthenticationFixture.LogoutUri("https://example.test/"));
        var authorize = await browser.GetAsync(AuthenticationFixture.AuthorizationUri());

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.StartsWith(AuthenticationFixture.RedirectUri, authorize.Headers.Location?.ToString()));
    }

}
