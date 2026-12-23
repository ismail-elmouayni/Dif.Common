namespace Dif.Common.Auth.Front.Tests.Session;

using System.Net;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.TestHost;
using Microsoft.AspNetCore.Authentication;

/// <summary>The session of the web sample with the options the package registers: nothing here replaces the options of a scheme.</summary>
public sealed class WebSessionTests
{
    private static AuthenticationTicket ExpiringTicket => SessionDoubles.CookieTicket("at-1", "rt-1", DateTimeOffset.UtcNow.AddSeconds(10));

    [Fact]
    public async Task Request_WhenTokenIsNearExpiry_ShouldRefreshWithTheRegisteredClientAndRenewTheCookie()
    {
        // Arrange
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300);
        await using var host = await WebSampleHost.StartAsync(endpoint);
        using var browser = host.SignedInBrowser(ExpiringTicket);

        // Act
        var response = await browser.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Contains("owner@example.test", html),
            () => Assert.Equal([SampleClients.Web], endpoint.Clients),
            () => Assert.DoesNotContain("expires=", Assert.Single(WebSampleHost.SessionCookies(response))));
    }

    [Fact]
    public async Task Requests_WhenTheyPresentTheSameRefreshToken_ShouldShareOneRefresh()
    {
        // Arrange
        var endpoint = new RotatingTokenEndpoint("rt-1", expiresIn: 300, delayMs: 100);
        await using var host = await WebSampleHost.StartAsync(endpoint);
        using var browser = host.SignedInBrowser(ExpiringTicket);

        // Act
        var together = await Task.WhenAll(browser.GetAsync("/"), browser.GetAsync("/"), browser.GetAsync("/"));
        var late = await browser.GetAsync("/");

        // Assert
        Assert.Multiple(
            () => Assert.All(together.Append(late), response => Assert.Equal(HttpStatusCode.OK, response.StatusCode)),
            () => Assert.Equal(["rt-1"], endpoint.Calls),
            () => Assert.Empty(endpoint.Rejected));
    }

    [Fact]
    public async Task Request_WhenTheServerCannotBeReached_ShouldKeepTheSession()
    {
        // Arrange
        await using var host = await WebSampleHost.StartAsync(new UnreachableEndpoint());
        using var browser = host.SignedInBrowser(ExpiringTicket);

        // Act
        var response = await browser.GetAsync("/");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Empty(WebSampleHost.SessionCookies(response)));
    }

    [Fact]
    public async Task Request_WhenTheServerRefusesTheRefreshToken_ShouldEndTheSession()
    {
        // Arrange
        await using var host = await WebSampleHost.StartAsync(new RotatingTokenEndpoint("another", expiresIn: 300));
        using var browser = host.SignedInBrowser(ExpiringTicket);

        // Act
        var response = await browser.GetAsync("/");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode),
            () => Assert.StartsWith(WebSampleHost.AuthorityUri + "/connect/authorize", response.Headers.Location?.OriginalString),
            () => Assert.Contains(response.Headers.GetValues("Set-Cookie"), WebSampleHost.RemovesTheSession));
    }

    [Fact]
    public async Task Request_WhenSignedIn_ShouldKeepTheTokensOutOfThePageTheCookiesAndTheLogs()
    {
        // Arrange
        await using var host = await WebSampleHost.StartAsync(new RotatingTokenEndpoint("rt-1", expiresIn: 300));
        using var browser = host.SignedInBrowser(ExpiringTicket);
        host.AnswerSignOut(HttpStatusCode.NoContent);

        // Act
        var page = await browser.GetAsync("/");
        var html = await page.Content.ReadAsStringAsync();
        var signOut = await browser.GetAsync("/Account/Logout");

        // Assert
        var cookies = WebSampleHost.SetCookies(page).Concat(WebSampleHost.SetCookies(signOut)).ToList();
        string[] tokens = ["at-1", "at-2", "rt-1", "rt-2"];
        Assert.Multiple(
            () => Assert.NotEmpty(host.Logs),
            () => Assert.NotEmpty(cookies),
            () => Assert.All(cookies, cookie => Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase)),
            () => Assert.All(tokens, token => Assert.DoesNotMatch($@"\b{token}\b", html)),
            () => Assert.All(tokens, token => Assert.DoesNotMatch($@"\b{token}\b", string.Join('\n', cookies))),
            () => Assert.All(tokens, token => Assert.DoesNotMatch($@"\b{token}\b", host.Logs)));
    }

    [Fact]
    public async Task ProtectedPage_WhenAnonymous_ShouldStartTheSignInAndComeBack()
    {
        // Arrange
        await using var host = await WebSampleHost.StartAsync();
        using var browser = host.Browser();

        // Act
        var response = await browser.GetAsync("/");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode),
            () => Assert.Equal("/", host.ReturnAddress(response)));
    }
}
