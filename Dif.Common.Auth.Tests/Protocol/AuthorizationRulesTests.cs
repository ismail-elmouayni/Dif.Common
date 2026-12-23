namespace Dif.Common.Auth.Tests.Protocol;

using System.Net;
using System.Text.Json;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.Auth.TestHost;
using Dif.Common.Auth.Tests.Flows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Server;

/// <summary>What the authorization server refuses, what it advertises, and where the extensions of a host run.</summary>
[Collection(AuthenticationCollection.Name)]
public class AuthorizationRulesTests(AuthenticationFixture fixture)
{
    [Fact]
    public async Task Authorize_WhenChallengeIsPlainOrMissing_ShouldRefuseWithoutACode()
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var uri = AuthenticationFixture.AuthorizationUri();

        // Act
        var plain = await browser.GetAsync(uri.Replace("code_challenge_method=S256", "code_challenge_method=plain", StringComparison.Ordinal));
        var missing = await browser.GetAsync(uri.Replace($"code_challenge={new string('A', 43)}&code_challenge_method=S256&", string.Empty, StringComparison.Ordinal));

        var plainBody = await plain.Content.ReadAsStringAsync();
        var missingBody = await missing.Content.ReadAsStringAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, plain.StatusCode),
            () => Assert.Contains("invalid_request", plainBody),
            () => Assert.Null(plain.Headers.Location),
            () => Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode),
            () => Assert.Contains("invalid_request", missingBody),
            () => Assert.Null(missing.Headers.Location));
    }

    [Theory]
    [InlineData("https://attacker.example.test/signin-oidc")]
    [InlineData("https://localhost:5002/signin-oidc/extra")]
    [InlineData("http://localhost:5002/signin-oidc")]
    public async Task Authorize_WhenReturnAddressIsNotRegistered_ShouldRefuseWithoutRedirecting(string redirectUri)
    {
        // Arrange
        using var browser = fixture.CreateBrowser();
        var uri = AuthenticationFixture.AuthorizationUri()
            .Replace(Uri.EscapeDataString(AuthenticationFixture.RedirectUri), Uri.EscapeDataString(redirectUri), StringComparison.Ordinal);

        // Act
        var response = await browser.GetAsync(uri);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
            () => Assert.Null(response.Headers.Location));
    }

    [Fact]
    public async Task Refresh_WhenTokenWasAlreadyExchanged_ShouldRefuseTheSecondUse()
    {
        // Arrange
        var tokens = await fixture.SignInAsync(await RegisterAsync());
        using var client = fixture.CreateBrowser();

        // Act
        var first = await AuthenticationFixture.RefreshAsync(client, tokens.RefreshToken);
        var second = await AuthenticationFixture.RefreshAsync(client, tokens.RefreshToken);
        var body = await second.Content.ReadAsStringAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, first.StatusCode),
            () => Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode),
            () => Assert.Contains("invalid_grant", body));
    }

    [Fact]
    public async Task Code_WhenUsedTwice_ShouldBeRefusedTheSecondTime()
    {
        // Arrange
        var email = await RegisterAsync();
        using var browser = fixture.CreateBrowser();
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(browser, email);

        // Act
        var first = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);
        var second = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, first.StatusCode),
            () => Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode));
    }

    [Fact]
    public void TokenHandlers_WhenHostAddsOne_ShouldRunTheInactiveAccountCheckFirst()
    {
        // Arrange
        var handlers = fixture.Services.GetRequiredService<IOptions<OpenIddictServerOptions>>().Value.Handlers
            .Where(handler => handler.ContextType == typeof(OpenIddictServerEvents.HandleTokenRequestContext))
            .Select(handler => handler.ServiceDescriptor.ServiceType)
            .ToList();

        // Assert
        Assert.InRange(handlers.IndexOf(typeof(RejectInactiveAccountHandler)), 0, handlers.IndexOf(typeof(SampleTokenCheck)) - 1);
    }

    [Fact]
    public async Task HostTokenCheck_WhenAccountIsDisabled_ShouldNotRun()
    {
        // Arrange
        var email = await RegisterAsync();
        var tokens = await fixture.SignInAsync(email);
        var subject = AuthenticationFixture.ReadPayload(tokens.AccessToken).GetProperty("sub").GetString()!;
        var check = fixture.Services.GetRequiredService<SampleTokenCheck>();
        var before = check.Subjects.Count(value => value == subject);
        await DisableAsync(email);
        using var client = fixture.CreateBrowser();

        // Act
        var refresh = await AuthenticationFixture.RefreshAsync(client, tokens.RefreshToken);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(1, before),
            () => Assert.Equal(HttpStatusCode.BadRequest, refresh.StatusCode),
            () => Assert.Equal(before, check.Subjects.Count(value => value == subject)));
    }

    [Fact]
    public async Task AuthorizeStep_WhenItTakesTheRequest_ShouldAnswerOnlyForAnActiveSignedInAccount()
    {
        // Arrange
        var email = await RegisterAsync();
        using var browser = fixture.CreateBrowser();
        var uri = AuthenticationFixture.AuthorizationUri() + "&sample_consent=1";

        // Act
        var anonymous = await browser.GetAsync(uri);
        await AuthenticationFixture.AuthorizeAsync(browser, email);
        var signedIn = await browser.GetStringAsync(uri);
        var notMine = await browser.GetAsync(AuthenticationFixture.AuthorizationUri());
        await DisableAsync(email);
        var disabled = await browser.GetAsync(uri);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("/Identity/Login", anonymous.Headers.Location?.AbsolutePath),
            () => Assert.Equal(SampleConsentStep.Answer, signedIn),
            () => Assert.StartsWith(AuthenticationFixture.RedirectUri, notMine.Headers.Location?.ToString()),
            () => Assert.Contains("error=access_denied", disabled.Headers.Location?.Query));
    }

    [Theory]
    [InlineData("/.well-known/openid-configuration")]
    [InlineData("/.well-known/oauth-authorization-server")]
    public async Task Discovery_WhenRead_ShouldAdvertiseTheEndpointsFlowsAndScopes(string path)
    {
        // Arrange
        using var client = fixture.CreateBrowser();

        // Act
        using var document = JsonDocument.Parse(await client.GetStringAsync(path));

        // Assert
        Assert.Multiple(
            () => Assert.Equal("https://localhost/connect/authorize", Text("authorization_endpoint")),
            () => Assert.Equal("https://localhost/connect/token", Text("token_endpoint")),
            () => Assert.Equal("https://localhost/connect/logout", Text("end_session_endpoint")),
            () => Assert.Equal("https://localhost/connect/revoke", Text("revocation_endpoint")),
            () => Assert.Equal(["authorization_code", "refresh_token"], List("grant_types_supported")),
            () => Assert.Equal(["code"], List("response_types_supported")),
            () => Assert.Equal(["S256"], List("code_challenge_methods_supported")),
            () => Assert.Equal(["openid", "offline_access", "profile", "email", "roles", "sample:read"], List("scopes_supported")));

        string? Text(string name) => document.RootElement.GetProperty(name).GetString();
        IEnumerable<string?> List(string name) => document.RootElement.GetProperty(name).EnumerateArray().Select(item => item.GetString());
    }

    [Fact]
    public async Task Tokens_WhenAccountHasARole_ShouldCarryItInBothTokens()
    {
        // Arrange
        var email = await RegisterAsync();
        await fixture.UpdateUserAsync(email, (user, users) => users.AddToRoleAsync(user, "operator"));
        using var browser = fixture.CreateBrowser();
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(browser, email);

        // Act
        var exchange = await AuthenticationFixture.ExchangeCodeAsync(browser, code, verifier);
        using var tokens = JsonDocument.Parse(await exchange.Content.ReadAsStringAsync());

        // Assert
        Assert.Multiple(
            () => Assert.Equal("operator", RoleOf("access_token")),
            () => Assert.Equal("operator", RoleOf("id_token")));

        string? RoleOf(string token) => AuthenticationFixture.ReadPayload(tokens.RootElement.GetProperty(token).GetString()!).GetProperty("role").GetString();
    }

    [Fact]
    public void Lifetimes_WhenNotConfigured_ShouldKeepTheDefaults()
    {
        var server = fixture.Services.GetRequiredService<IOptions<OpenIddictServerOptions>>().Value;

        Assert.Multiple(
            () => Assert.Equal(TimeSpan.FromMinutes(5), server.AuthorizationCodeLifetime),
            () => Assert.Equal(TimeSpan.FromMinutes(15), server.AccessTokenLifetime),
            () => Assert.Equal(TimeSpan.FromMinutes(20), server.IdentityTokenLifetime),
            () => Assert.Equal(TimeSpan.FromDays(14), server.RefreshTokenLifetime),
            () => Assert.Equal(TimeSpan.Zero, server.RefreshTokenReuseLeeway),
            () => Assert.False(server.DisableRollingRefreshTokens),
            () => Assert.True(server.RequireProofKeyForCodeExchange),
            () => Assert.True(server.DisableAccessTokenEncryption));
    }

    private async Task<string> RegisterAsync()
    {
        var email = $"rules-{Guid.NewGuid():N}@example.test";
        using var client = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        return email;
    }

    private Task DisableAsync(string email) => fixture.UpdateUserAsync(email, (user, _) =>
    {
        user.IsDisabled = true;
        return Task.CompletedTask;
    });
}
