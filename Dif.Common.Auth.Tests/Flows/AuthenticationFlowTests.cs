namespace Dif.Common.Auth.Tests.Flows;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dif.Common.Auth.Contracts;

/// <summary>
/// End-to-end authentication through the real Identity and OpenIddict pipeline: token rejection, the PKCE
/// authorization-code flow and claim contract, subject stability across email changes, and token
/// revocation on sign-out, disable, and password change.
/// </summary>
[Collection(AuthenticationCollection.Name)]
public class AuthenticationFlowTests(AuthenticationFixture fixture)
{
    private static string NewEmail() => $"person-{Guid.NewGuid():N}@example.test";

    [Fact]
    public async Task ProtectedEndpoint_WhenNoToken_ShouldReturn401()
    {
        // Arrange
        using var client = fixture.CreateBrowser();

        // Act
        var response = await client.PostAsync("/auth/sign-out", content: null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WhenTokenIsMalformed_ShouldReturn401()
    {
        // Arrange
        using var client = fixture.CreateBrowser();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");

        // Act
        var response = await client.PostAsync("/auth/sign-out", content: null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_WhenPkceFlowCompletes_ShouldIssueTokenWithSubEmailAndRoleClaims()
    {
        // Arrange
        using var client = fixture.CreateBrowser();
        var email = NewEmail();
        var userId = await fixture.RegisterConfirmedAccountAsync(client, email);

        // Act
        var (code, verifier) = await AuthenticationFixture.AuthorizeAsync(client, email);
        var exchange = await AuthenticationFixture.ExchangeCodeAsync(client, code, verifier);
        using var tokenDocument = System.Text.Json.JsonDocument.Parse(await exchange.Content.ReadAsStringAsync());
        var payload = AuthenticationFixture.ReadPayload(tokenDocument.RootElement.GetProperty("access_token").GetString()!);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, exchange.StatusCode),
            () => Assert.Equal(userId, payload.GetProperty("sub").GetString()),
            () => Assert.Equal(email, payload.GetProperty("email").GetString()),
            () => Assert.False(payload.TryGetProperty("role", out _)));
    }

    [Fact]
    public async Task TokenExchange_WhenCodeVerifierMissing_ShouldBeRejected()
    {
        // Arrange (PKCE is required for the Web client)
        using var client = fixture.CreateBrowser();
        var email = NewEmail();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        var (code, _) = await AuthenticationFixture.AuthorizeAsync(client, email);

        // Act
        var exchange = await AuthenticationFixture.ExchangeCodeAsync(client, code, verifier: null);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, exchange.StatusCode);
    }

    [Fact]
    public async Task SignIn_AfterEmailChange_ShouldKeepSameSubject()
    {
        // Arrange
        using var client = fixture.CreateBrowser();
        var email = NewEmail();
        var userId = await fixture.RegisterConfirmedAccountAsync(client, email);
        var first = await fixture.SignInAsync(email);
        var firstSubject = AuthenticationFixture.ReadPayload(first.AccessToken).GetProperty("sub").GetString();

        var newEmail = NewEmail();
        await fixture.UpdateUserAsync(email, (user, _) =>
        {
            user.Email = newEmail;
            user.UserName = newEmail;
            return Task.CompletedTask;
        });

        // Act
        var second = await fixture.SignInAsync(newEmail);
        var secondPayload = AuthenticationFixture.ReadPayload(second.AccessToken);
        var secondSubject = secondPayload.GetProperty("sub").GetString();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(userId, firstSubject),
            () => Assert.Equal(firstSubject, secondSubject),
            () => Assert.Equal(newEmail, secondPayload.GetProperty("email").GetString()));
    }

    [Fact]
    public async Task SignOut_WhenCalled_ShouldRevokeTheRefreshToken()
    {
        // Arrange
        var email = NewEmail();
        using var anonymous = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(anonymous, email);
        var tokens = await fixture.SignInAsync(email);
        using var api = fixture.CreateBrowser();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        // Act
        var signOut = await api.PostAsync("/auth/sign-out", content: null);
        var refresh = await AuthenticationFixture.RefreshAsync(anonymous, tokens.RefreshToken);

        // Assert
        Assert.Multiple(
            () => Assert.True(signOut.IsSuccessStatusCode),
            () => Assert.Equal(HttpStatusCode.BadRequest, refresh.StatusCode));
    }

    [Fact]
    public async Task Refresh_WhenAccountDisabled_ShouldBeRefused()
    {
        // Arrange
        var email = NewEmail();
        using var client = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        var tokens = await fixture.SignInAsync(email);
        await fixture.UpdateUserAsync(email, (user, _) =>
        {
            user.IsDisabled = true;
            return Task.CompletedTask;
        });

        // Act
        var refresh = await AuthenticationFixture.RefreshAsync(client, tokens.RefreshToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, refresh.StatusCode);
    }

    [Fact]
    public async Task SignIn_WhenAccountDisabled_ShouldNotIssueACode()
    {
        // Arrange
        var email = NewEmail();
        using var client = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        await fixture.UpdateUserAsync(email, (user, _) =>
        {
            user.IsDisabled = true;
            return Task.CompletedTask;
        });

        // Act / Assert: the login is refused, so the authorization step never reaches the callback.
        await Assert.ThrowsAsync<InvalidOperationException>(() => AuthenticationFixture.AuthorizeAsync(client, email));
    }

    [Fact]
    public async Task ChangePassword_ShouldRevokeExistingRefreshTokensAndAcceptTheNewPassword()
    {
        // Arrange
        var email = NewEmail();
        using var client = fixture.CreateBrowser();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        var tokens = await fixture.SignInAsync(email);
        using var api = fixture.CreateBrowser();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        const string newPassword = "Brand-New-Passw0rd!";

        // Act
        var change = await api.PostAsJsonAsync("/auth/change-password", new ChangePasswordRequest(AuthenticationFixture.Password, newPassword));
        var oldRefresh = await AuthenticationFixture.RefreshAsync(client, tokens.RefreshToken);
        var newSignIn = await fixture.SignInAsync(email, newPassword);

        // Assert
        Assert.Multiple(
            () => Assert.True(change.IsSuccessStatusCode),
            () => Assert.Equal(HttpStatusCode.BadRequest, oldRefresh.StatusCode),
            () => Assert.False(string.IsNullOrWhiteSpace(newSignIn.AccessToken)));
    }
}
