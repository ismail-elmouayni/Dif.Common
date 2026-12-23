namespace Dif.Common.Auth.Front.Tests.Views;

using System.Net;
using Dif.Common.Auth.Client.Http;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Front.Tests.Support;
using FluentAssertions;

/// <summary>The views inside the pages of a host, over HTTP: the static form, the referrer policy and the shared files.</summary>
public sealed class AccountPagesTests : IAsyncLifetime
{
    private WebSampleHost _host = null!;

    public async Task InitializeAsync() => _host = await WebSampleHost.StartAsync();

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact]
    public async Task StaticRegistrationForm_WhenPosted_ShouldBindInsideTheChildView()
    {
        // Arrange
        _host.Api.Setup(client => client.RegisterAsync(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthResult<RegisterUserResponse>(HttpStatusCode.OK, new("ok"), null, new Dictionary<string, string[]>()));

        // Act
        using var response = await _host.PostRegistrationAsync("owner@example.test", "Correct-Horse-42!");
        var html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => _host.Api.Verify(client => client.RegisterAsync(new RegisterUserRequest("owner@example.test", "Correct-Horse-42!", null), It.IsAny<CancellationToken>()), Times.Once),
            () => Assert.Contains("role=\"status\"", html),
            () => Assert.DoesNotContain("<form", html));
    }

    [Fact]
    public async Task StaticRegistrationForm_WhenPostedWithoutEmail_ShouldShowTheMessageAndCallNothing()
    {
        // Act
        using var response = await _host.PostRegistrationAsync(string.Empty, "Correct-Horse-42!");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        // Assert
        Assert.Multiple(
            () => Assert.Contains("L'adresse e-mail est obligatoire.", html),
            () => Assert.DoesNotContain("L'adresse e-mail n'est pas valide.", html),
            () => _host.Api.VerifyNoOtherCalls());
    }

    [Theory]
    [InlineData("/password-reset")]
    [InlineData("/password-reset/confirm?email=owner%40example.test&token=tok-2")]
    public async Task ResetPages_SendReferrerPolicyNoReferrer_AndTheMatchingMetaTag(string url)
    {
        // Arrange
        using var client = _host.Browser();

        // Act
        using var response = await client.GetAsync(url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle().Which.Should().Be("no-referrer");
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<meta name=\"referrer\" content=\"no-referrer\"");
    }

    [Fact]
    public async Task ResetPages_RenderTheDefaultSignInLink()
    {
        // Arrange
        using var client = _host.Browser();

        // Act
        using var response = await client.GetAsync("/password-reset");

        // Assert
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("href=\"/Account/Login\"");
    }

    [Fact]
    public async Task OtherPages_DoNotSetReferrerPolicy()
    {
        // Arrange
        using var client = _host.Browser();

        // Act
        using var response = await client.GetAsync("/Account/Login");

        // Assert
        response.Headers.Contains("Referrer-Policy").Should().BeFalse();
    }

    [Theory]
    [InlineData("/_content/Dif.Common.Auth.Web/password-visibility.js")]
    [InlineData("/_content/Dif.Common.Auth.Web/auth.css")]
    [InlineData("/Dif.Common.Auth.TestHost.styles.css")]
    public async Task SharedFile_WhenRequested_ShouldBeServed(string url)
    {
        // Arrange
        using var client = _host.Browser();

        // Act
        using var response = await client.GetAsync(url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
