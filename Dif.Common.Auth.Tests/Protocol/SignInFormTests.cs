namespace Dif.Common.Auth.Tests.Protocol;

using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Dif.Common.Auth.Tests.Flows;

/// <summary>The sign-in form itself: one answer for every refusal, lockout, antiforgery and local return addresses.</summary>
[Collection(AuthenticationCollection.Name)]
public class SignInFormTests(AuthenticationFixture fixture)
{
    [Fact]
    public async Task Post_WhenAccountIsUnknownWrongOrUnconfirmed_ShouldAnswerIdentically()
    {
        // Arrange
        var known = await RegisterAsync(confirm: true);
        var unconfirmed = await RegisterAsync(confirm: false);

        // Act
        var wrongPassword = await PostAsync(known, "Wrong-Horse-1!");
        var unknown = await PostAsync("nobody@example.test", AuthenticationFixture.Password);
        var notConfirmed = await PostAsync(unconfirmed, AuthenticationFixture.Password);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, wrongPassword.Status),
            () => Assert.Contains("role=\"alert\"", wrongPassword.Html),
            () => Assert.Equal(wrongPassword, unknown),
            () => Assert.Equal(wrongPassword, notConfirmed));
    }

    [Fact]
    public async Task Post_WhenFivePasswordsWereWrong_ShouldRefuseTheRightOne()
    {
        // Arrange
        var email = await RegisterAsync(confirm: true);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await PostAsync(email, "Wrong-Horse-1!");
        }

        // Act
        var answer = await PostAsync(email, AuthenticationFixture.Password);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, answer.Status),
            () => Assert.Contains("role=\"alert\"", answer.Html));
    }

    [Fact]
    public async Task Post_WhenAntiforgeryValueIsMissing_ShouldReturn400()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();

        // Act
        var response = await browser.PostAsync("/Identity/Login", new FormUrlEncodedContent([new("email", "a@example.test"), new("password", "x")]));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/connect/authorize?a=1", "/connect/authorize?a=1")]
    [InlineData("https://attacker.example.test/", "/")]
    [InlineData("//attacker.example.test/", "/")]
    [InlineData("/\\attacker.example.test/", "/")]
    public async Task Post_WhenSignedIn_ShouldReturnOnlyToALocalAddress(string returnUrl, string expected)
    {
        // Arrange
        var email = await RegisterAsync(confirm: true);

        // Act
        var answer = await PostAsync(email, AuthenticationFixture.Password, returnUrl);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Redirect, answer.Status),
            () => Assert.Equal(expected, answer.Location));
    }

    [Fact]
    public async Task Page_WhenServed_ShouldNotBeCachedOrFramed()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();

        // Act
        var response = await browser.GetAsync("/Identity/Login");

        // Assert
        Assert.Multiple(
            () => Assert.Contains("no-store", response.Headers.CacheControl?.ToString()),
            () => Assert.Equal("SAMEORIGIN", response.Headers.GetValues("X-Frame-Options").Single()));
    }

    private async Task<string> RegisterAsync(bool confirm)
    {
        var email = $"form-{Guid.NewGuid():N}@example.test";
        using var client = fixture.CreateBrowser();
        if (confirm)
        {
            await fixture.RegisterConfirmedAccountAsync(client, email);
        }
        else
        {
            (await client.PostAsJsonAsync("/auth/register", new { Email = email, AuthenticationFixture.Password, DisplayName = "Pending" })).EnsureSuccessStatusCode();
        }

        return email;
    }

    private async Task<Answer> PostAsync(string email, string password, string returnUrl = "/")
    {
        const string antiforgeryPattern = "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"";
        using var browser = fixture.CreateBrowser();
        var page = await browser.GetStringAsync("/Identity/Login");
        var response = await browser.PostAsync("/Identity/Login", new FormUrlEncodedContent(
        [
            new("email", email),
            new("password", password),
            new("returnUrl", returnUrl),
            new("__RequestVerificationToken", Regex.Match(page, antiforgeryPattern).Groups[1].Value),
        ]));
        var html = Regex.Replace(await response.Content.ReadAsStringAsync(), antiforgeryPattern, string.Empty);
        return new Answer(response.StatusCode, response.Headers.Location?.OriginalString, html);
    }

    private sealed record Answer(HttpStatusCode Status, string? Location, string Html);
}
