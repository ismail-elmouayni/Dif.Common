namespace Dif.Common.Auth.Tests.Flows;

using System.Net;
using System.Net.Http.Json;
using Dif.Common.Auth.Contracts;
using Dif.Common.Auth.Domain;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.Auth.TestHost;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The full recovery flow through the real Identity, OpenIddict and HTTP pipeline with the captured mail, plus the account
/// rules that only an end-to-end run proves: disabled accounts, token reuse, cross-account tokens and the confirmation check.
/// </summary>
[Collection(AuthenticationCollection.Name)]
public class PasswordResetFlowTests(AuthenticationFixture fixture)
{
    private const string _newPassword = "New-Horse-43!";
    private const string _acknowledgement = "Si cette adresse correspond a un compte eligible, vous recevrez un e-mail contenant les instructions de reinitialisation.";

    [Fact]
    public async Task ResetFlow_WhenEligibleAccountChoosesNewPassword_ShouldReplaceOldPasswordAndNotifyTheAccountHolder()
    {
        // Arrange
        var email = UniqueEmail("flow");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);

        // Act
        var request = await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var requestMessage = await MessageOfAsync(request);
        var reset = await fixture.Emails.WaitForResetAsync(email);
        var confirm = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, _newPassword));
        await WaitUntilAsync(() => fixture.Emails.Sent.Any(message => message.To == email && message.TemplateId == EmailTemplateIds.PasswordChanged));
        var notified = fixture.Emails.Sent.Any(message => message.To == email && message.TemplateId == EmailTemplateIds.PasswordChanged);
        var oldPasswordAccepted = await TrySignInAsync(email, AuthenticationFixture.Password);
        var newPasswordAccepted = await TrySignInAsync(email, _newPassword);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, request.StatusCode),
            () => Assert.Equal(_acknowledgement, requestMessage),
            () => Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode),
            () => Assert.True(notified),
            () => Assert.False(oldPasswordAccepted),
            () => Assert.True(newPasswordAccepted));
    }

    [Fact]
    public async Task ResetRequest_WhenAddressIsUnknownOrUnconfirmed_ShouldAnswerIdenticallyAndSendNothing()
    {
        // Arrange
        var unconfirmed = UniqueEmail("unconfirmed");
        var unknown = UniqueEmail("unknown");
        var client = fixture.CreateClient();
        await client.PostAsJsonAsync("/auth/register", new { Email = unconfirmed, Password = AuthenticationFixture.Password, DisplayName = "Pending" });
        var witness = UniqueEmail("witness");
        await fixture.RegisterConfirmedAccountAsync(client, witness);

        // Act
        var forUnknown = await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(unknown));
        var forUnknownMessage = await MessageOfAsync(forUnknown);
        var forUnconfirmed = await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(unconfirmed));
        var forUnconfirmedMessage = await MessageOfAsync(forUnconfirmed);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(witness));
        await fixture.Emails.WaitForResetAsync(witness);
        var sentToNonEligible = fixture.Emails.Sent.Any(
            message => message.TemplateId == EmailTemplateIds.PasswordReset && (message.To == unknown || message.To == unconfirmed));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(forUnknown.StatusCode, forUnconfirmed.StatusCode),
            () => Assert.Equal(forUnknownMessage, forUnconfirmedMessage),
            () => Assert.False(sentToNonEligible));
    }

    [Fact]
    public async Task ResetConfirm_WhenAccountIsDisabledAfterTheLinkWasIssued_ShouldRejectWithInvalidLinkAndKeepItDisabled()
    {
        // Arrange
        var email = UniqueEmail("disabled");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var reset = await fixture.Emails.WaitForResetAsync(email);
        await SetDisabledAsync(email);

        // Act
        var confirm = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, _newPassword));
        var stillDisabled = await IsDisabledAsync(email);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode),
            () => Assert.True(stillDisabled));
    }

    [Fact]
    public async Task ResetConfirm_WhenConfirmationDiffers_ShouldReturnFieldErrorAndKeepTheTokenUsable()
    {
        // Arrange
        var email = UniqueEmail("mismatch");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var reset = await fixture.Emails.WaitForResetAsync(email);

        // Act
        var mismatch = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, "Other-Horse-44!"));
        var retry = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, _newPassword));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode),
            () => Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode));
    }

    [Fact]
    public async Task ResetConfirm_WhenTokenIsReusedOrBelongsToAnotherAccount_ShouldFailWithTheSameInvalidLink()
    {
        // Arrange
        var email = UniqueEmail("reuse");
        var other = UniqueEmail("other");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        await fixture.RegisterConfirmedAccountAsync(client, other);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var reset = await fixture.Emails.WaitForResetAsync(email);
        await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, _newPassword));

        // Act
        var reused = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, "Third-Horse-45!", "Third-Horse-45!"));
        var reusedBody = await reused.Content.ReadAsStringAsync();
        var crossAccount = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(other, reset.Token, "Third-Horse-45!", "Third-Horse-45!"));
        var crossBody = await crossAccount.Content.ReadAsStringAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode),
            () => Assert.Equal(HttpStatusCode.BadRequest, crossAccount.StatusCode),
            () => Assert.Equal(reusedBody, crossBody));
    }

    [Fact]
    public async Task ResetRequest_WhenFourthRequestForSameAddressInAnHour_ShouldStillAcknowledgeButSendNothingMore()
    {
        // Arrange
        var email = UniqueEmail("throttle");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);

        // Act
        var messages = new List<string>();
        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var response = await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
            statuses.Add(response.StatusCode);
            messages.Add(await MessageOfAsync(response));
        }

        await fixture.Emails.WaitForResetAsync(email);
        await WaitUntilAsync(() => fixture.Emails.Resets.Count(reset => reset.To == email) >= 3);
        await Task.Delay(300);
        var sentCount = fixture.Emails.Resets.Count(reset => reset.To == email);

        // Assert
        Assert.Multiple(
            () => Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status)),
            () => Assert.All(messages, message => Assert.Equal(_acknowledgement, message)),
            () => Assert.Equal(3, sentCount));
    }

    [Fact]
    public async Task ResetRequest_WhenAccountIsEligible_ShouldLeaveThePasswordLockoutAndSessionsUnchanged()
    {
        // Arrange
        var email = UniqueEmail("untouched");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        var session = await fixture.SignInAsync(email);
        using var tokenClient = fixture.CreateBrowser();
        var stampBefore = await SecurityStampAsync(email);
        var lockoutBefore = await LockoutEndAsync(email);

        // Act
        var request = await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        await fixture.Emails.WaitForResetAsync(email);
        var refresh = await AuthenticationFixture.RefreshAsync(tokenClient, session.RefreshToken);
        var stillSignsIn = await TrySignInAsync(email, AuthenticationFixture.Password);
        var stampAfter = await SecurityStampAsync(email);
        var lockoutAfter = await LockoutEndAsync(email);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, request.StatusCode),
            () => Assert.Equal(stampBefore, stampAfter),
            () => Assert.Equal(lockoutBefore, lockoutAfter),
            () => Assert.True(refresh.IsSuccessStatusCode),
            () => Assert.True(stillSignsIn));
    }

    [Fact]
    public async Task ResetConfirm_WhenTwoSubmissionsRaceForOneToken_ShouldAcceptExactlyOne()
    {
        // Arrange
        var email = UniqueEmail("race");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var reset = await fixture.Emails.WaitForResetAsync(email);
        var candidates = new[] { "Race-Horse-46!", "Racer-Horse-47!", "Rival-Horse-48!" };

        // Act
        var responses = await Task.WhenAll(candidates.Select(password =>
            fixture.CreateClient().PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, password, password))));
        var outcomes = new List<(HttpStatusCode Status, string Body, string Password)>();
        for (var index = 0; index < responses.Length; index++)
        {
            outcomes.Add((responses[index].StatusCode, await responses[index].Content.ReadAsStringAsync(), candidates[index]));
        }

        var winners = outcomes.Where(outcome => outcome.Status == HttpStatusCode.NoContent).ToList();
        var losers = outcomes.Where(outcome => outcome.Status != HttpStatusCode.NoContent).ToList();
        var reusedAfterRace = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, "Late-Horse-49!", "Late-Horse-49!"));
        var invalidLinkBody = await reusedAfterRace.Content.ReadAsStringAsync();
        var winnerSignsIn = winners.Count == 1 && await TrySignInAsync(email, winners[0].Password);
        var oldPasswordSignsIn = await TrySignInAsync(email, AuthenticationFixture.Password);

        // Assert: the losers get the same outcome as a reused link, not a separate concurrency message.
        Assert.Multiple(
            () => Assert.Single(winners),
            () => Assert.Equal(candidates.Length - 1, losers.Count),
            () => Assert.All(losers, loser => Assert.Equal(HttpStatusCode.BadRequest, loser.Status)),
            () => Assert.All(losers, loser => Assert.Equal(invalidLinkBody, loser.Body)),
            () => Assert.True(winnerSignsIn),
            () => Assert.False(oldPasswordSignsIn));
    }

    [Fact]
    public async Task ResetFlow_WhenPasswordIsReset_ShouldRotateSecurityStampAndEndTheRefreshSessions()
    {
        // Arrange
        var email = UniqueEmail("stamp");
        var client = fixture.CreateClient();
        await fixture.RegisterConfirmedAccountAsync(client, email);
        var session = await fixture.SignInAsync(email);
        var control = await fixture.SignInAsync(email);
        var stampBefore = await SecurityStampAsync(email);
        // OpenIddict accepts only HTTPS transport, so token calls go through the browser-style client.
        using var tokenClient = fixture.CreateBrowser();
        var controlRefresh = await AuthenticationFixture.RefreshAsync(tokenClient, control.RefreshToken);
        await client.PostAsJsonAsync("/auth/password-reset/request", new RequestPasswordResetRequest(email));
        var reset = await fixture.Emails.WaitForResetAsync(email);

        // Act
        var confirm = await client.PostAsJsonAsync("/auth/password-reset/confirm", new ResetPasswordRequest(email, reset.Token, _newPassword, _newPassword));
        var stampAfter = await SecurityStampAsync(email);
        var oldRefresh = await AuthenticationFixture.RefreshAsync(tokenClient, session.RefreshToken);
        var accessTokenLifetime = LifetimeSeconds(session.AccessToken);

        // Assert: the access token stays valid until its own expiry, bounded by the 15 minute default.
        Assert.Multiple(
            () => Assert.True(controlRefresh.IsSuccessStatusCode),
            () => Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode),
            () => Assert.NotEqual(stampBefore, stampAfter),
            () => Assert.Equal(HttpStatusCode.BadRequest, oldRefresh.StatusCode),
            () => Assert.Equal(15 * 60, accessTokenLifetime));
    }

    private static string UniqueEmail(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.test";

    private async Task<string> SecurityStampAsync(string email)
    {
        using var scope = fixture.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The account does not exist.");
        return await users.GetSecurityStampAsync(user) ?? string.Empty;
    }

    private async Task<DateTimeOffset?> LockoutEndAsync(string email)
    {
        using var scope = fixture.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The account does not exist.");
        return await users.GetLockoutEndDateAsync(user);
    }

    /// <summary>Lifetime of an access token in seconds, from the signed payload (<c>exp - iat</c>).</summary>
    private static long LifetimeSeconds(string accessToken)
    {
        var payload = AuthenticationFixture.ReadPayload(accessToken);
        return payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64();
    }

    private static async Task<string> MessageOfAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<RequestPasswordResetResponse>())!.Message;

    private async Task<bool> TrySignInAsync(string email, string password)
    {
        try
        {
            await fixture.SignInAsync(email, password);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private async Task SetDisabledAsync(string email)
    {
        using var scope = fixture.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The account does not exist.");
        user.IsDisabled = true;
        await users.UpdateAsync(user);
    }

    private async Task<bool> IsDisabledAsync(string email)
    {
        using var scope = fixture.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        return (await users.FindByEmailAsync(email))?.IsDisabled ?? false;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMilliseconds = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }
    }
}
