namespace Dif.Common.Auth.Tests.Application.ResetPassword;

using Dif.Common.ResultExtensions.Errors;
using Dif.Common.Auth.Application.ResetPassword;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;

public class ResetPasswordCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenIdentityAcceptsToken_ShouldSucceed()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture().WithIdentityResult(Dif.Common.ResultExtensions.ResultExtensions.Success());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task HandleAsync_WhenTokenIsRejectedAsReusedOrExpired_ShouldFailWithGenericMessage()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture().WithIdentityResult(ResetPasswordCommandHandlerFixture.InvalidToken());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command("used-up"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(ResetPasswordCommandHandlerFixture.InvalidTokenMessage, result.Errors[0].Message));
    }

    [Fact]
    public async Task HandleAsync_WhenConfirmationDiffers_ShouldFailWithConfirmationFieldErrorWithoutCallingIdentity()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture().WithIdentityResult(Dif.Common.ResultExtensions.ResultExtensions.Success());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command(confirm: "Other-Passw0rd!"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(0, fixture.IdentityCalls),
            () => Assert.Empty(fixture.Queue.Accepted),
            () => Assert.Equal("ConfirmPassword", ((ValidationError)result.Errors[0]).PropertyName));
    }

    [Fact]
    public async Task HandleAsync_WhenResetSucceeds_ShouldQueuePasswordChangedNotificationWithoutSecrets()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture().WithIdentityResult(Dif.Common.ResultExtensions.ResultExtensions.Success());
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command("secret-token"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Single(fixture.Queue.Accepted),
            () => Assert.Equal(EmailTemplateIds.PasswordChanged, fixture.Queue.Accepted[0].TemplateId),
            () => Assert.Equal(ResetPasswordCommandHandlerFixture.Email, fixture.Queue.Accepted[0].To),
            () => Assert.Equal(["changed_at"], fixture.Queue.Accepted[0].Context.Values.Keys),
            () => Assert.Equal("12/12/2026 09:30 UTC", fixture.Queue.Accepted[0].Context.Values["changed_at"]));
    }

    [Fact]
    public async Task HandleAsync_WhenNotificationCannotBeQueued_ShouldKeepTheResetSuccessful()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture()
            .WithIdentityResult(Dif.Common.ResultExtensions.ResultExtensions.Success())
            .WithQueueThrowing();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains(fixture.Logger.Messages, line => line.Contains("Password change notification not delivered", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task HandleAsync_WhenResetRejected_ShouldNotQueueNotification()
    {
        // Arrange
        var fixture = new ResetPasswordCommandHandlerFixture().WithIdentityResult(ResetPasswordCommandHandlerFixture.InvalidToken());
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(ResetPasswordCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Empty(fixture.Queue.Accepted);
    }

    [Fact]
    public void ToString_WhenCommandIsLogged_ShouldRedactEmailTokenAndPasswords()
    {
        // Arrange
        var command = ResetPasswordCommandHandlerFixture.Command("secret-token");

        // Act
        var text = command.ToString();

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain("secret-token", text),
            () => Assert.DoesNotContain(ResetPasswordCommandHandlerFixture.NewPassword, text),
            () => Assert.DoesNotContain(ResetPasswordCommandHandlerFixture.Email, text));
    }

    [Fact]
    public async Task HandleAsync_WhenResetSucceeds_ShouldNotifyTheStoredAccountAddressNotTheTypedOne()
    {
        // Arrange: the notice goes to the address the account is registered with.
        const string storedEmail = "registered.owner@example.test";
        var fixture = new ResetPasswordCommandHandlerFixture().WithStoredAccountEmail(storedEmail);
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new ResetPasswordCommand(ResetPasswordCommandHandlerFixture.Email, "tok", ResetPasswordCommandHandlerFixture.NewPassword, ResetPasswordCommandHandlerFixture.NewPassword), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(fixture.Queue.Accepted),
            () => Assert.Equal(storedEmail, fixture.Queue.Accepted[0].To));
    }
}
