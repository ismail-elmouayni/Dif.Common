namespace Dif.Common.Auth.Front.Tests.Session;

using System.Net;
using System.Web;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.TestHost;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>The sign-in and sign-out endpoints and the session cookie, in the web sample.</summary>
public sealed class AccountEndpointsTests : IAsyncLifetime
{
    private WebSampleHost _host = null!;

    public async Task InitializeAsync() => _host = await WebSampleHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task Login_WhenRequested_ShouldRedirectToAuthorizeWithPkce()
    {
        // Arrange
        using var browser = _host.Browser();

        // Act
        var response = await browser.GetAsync("/Account/Login?returnUrl=%2Fcompanies");
        var location = response.Headers.Location;
        Assert.NotNull(location);
        var query = HttpUtility.ParseQueryString(location.Query);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode),
            () => Assert.Equal(WebSampleHost.AuthorityUri + "/connect/authorize", location.GetLeftPart(UriPartial.Path)),
            () => Assert.Equal(SampleClients.Web, query["client_id"]),
            () => Assert.Equal("code", query["response_type"]),
            () => Assert.Equal("S256", query["code_challenge_method"]),
            () => Assert.False(string.IsNullOrEmpty(query["code_challenge"])),
            () => Assert.Contains("email", query["scope"]!.Split(' ')),
            () => Assert.Contains("profile", query["scope"]!.Split(' ')),
            () => Assert.Contains("roles", query["scope"]!.Split(' ')),
            () => Assert.Contains("offline_access", query["scope"]!.Split(' ')));
    }

    [Theory]
    [InlineData("/orders?page=2", "/orders?page=2")]
    [InlineData("https://other.test/", "/")]
    [InlineData("//other.test/", "/")]
    [InlineData("/\\other.test/", "/")]
    [InlineData(null, "/")]
    public async Task Login_WhenReturnAddressIsGiven_ShouldKeepOnlyALocalOne(string? returnUrl, string expected)
    {
        // Arrange
        using var browser = _host.Browser();

        // Act
        var response = await browser.GetAsync("/Account/Login" + (returnUrl is null ? null : "?returnUrl=" + Uri.EscapeDataString(returnUrl)));

        // Assert
        Assert.Equal(expected, _host.ReturnAddress(response));
    }

    [Fact]
    public void SessionCookie_WhenConfigured_ShouldUseSecureAttributes()
    {
        // Act
        var cookie = _host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).Cookie;

        // Assert
        Assert.Multiple(
            () => Assert.True(cookie.HttpOnly),
            () => Assert.Equal(CookieSecurePolicy.Always, cookie.SecurePolicy),
            () => Assert.Equal(SameSiteMode.Lax, cookie.SameSite),
            () => Assert.Equal(WebSampleHost.CookieName, cookie.Name));
    }

    [Fact]
    public async Task Logout_WhenSignedIn_ShouldRevokeTokensClearCookieAndEndIdentitySession()
    {
        // Arrange
        using var browser = _host.SignedInBrowser(WebSampleHost.FreshTicket());
        _host.AnswerSignOut(HttpStatusCode.NoContent);

        // Act
        var response = await browser.GetAsync("/Account/Logout");
        var location = response.Headers.Location;
        Assert.NotNull(location);
        var query = HttpUtility.ParseQueryString(location.Query);
        var state = query["state"];
        Assert.NotNull(state);
        var callback = await browser.GetAsync("/signout-callback-oidc?state=" + Uri.EscapeDataString(state));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode),
            () => Assert.Equal(WebSampleHost.AuthorityUri + "/connect/logout", location.GetLeftPart(UriPartial.Path)),
            () => Assert.Equal(SampleClients.Web, query["client_id"]),
            () => Assert.Equal("id-token-1", query["id_token_hint"]),
            () => Assert.Equal("https://localhost/signout-callback-oidc", query["post_logout_redirect_uri"]),
            () => Assert.False(string.IsNullOrEmpty(query["state"])),
            () => Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode),
            () => Assert.Equal("/", callback.Headers.Location?.OriginalString),
            () => _host.Api.Verify(client => client.SignOutAsync(It.IsAny<CancellationToken>()), Times.Once),
            () => Assert.Contains(response.Headers.GetValues("Set-Cookie"), WebSampleHost.RemovesTheSession));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Logout_WhenRevocationFails_ShouldStillClearCookieAndEndIdentitySession(bool timeout)
    {
        // Arrange
        using var browser = _host.SignedInBrowser(WebSampleHost.FreshTicket());
        _host.AnswerSignOut(timeout ? null : HttpStatusCode.ServiceUnavailable);

        // Act
        var response = await browser.GetAsync("/Account/Logout");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode),
            () => Assert.Equal(WebSampleHost.AuthorityUri + "/connect/logout", response.Headers.Location?.GetLeftPart(UriPartial.Path)),
            () => Assert.Contains(response.Headers.GetValues("Set-Cookie"), WebSampleHost.RemovesTheSession),
            () => Assert.Contains("Token revocation during sign-out", _host.Logs));
    }
}
