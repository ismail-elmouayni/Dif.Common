namespace Dif.Common.Auth.Tests.Application.ChangePassword;

using Dif.Common.ResultExtensions;

public class ChangePasswordCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenUnauthenticated_ShouldFailWithUnauthorizedAndNotCallIdentity()
    {
        // Arrange
        var fixture = new ChangePasswordCommandHandlerFixture().AsAnonymous();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ChangePasswordCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("Unauthorized", result.Errors[0].Metadata["ErrorType"]),
            () => fixture.Identity.Verify(
                x => x.ChangePasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never));
    }

    [Fact]
    public async Task HandleAsync_WhenCurrentPasswordIsWrong_ShouldFail()
    {
        // Arrange
        var fixture = new ChangePasswordCommandHandlerFixture()
            .AsAuthenticated()
            .WithIdentityResult(ChangePasswordCommandHandlerFixture.WrongCurrentPassword());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ChangePasswordCommandHandlerFixture.Command("wrong"), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public async Task HandleAsync_WhenAuthenticatedAndCurrentPasswordCorrect_ShouldChangeForCallerSubject()
    {
        // Arrange
        var fixture = new ChangePasswordCommandHandlerFixture()
            .AsAuthenticated()
            .WithIdentityResult(ResultExtensions.Success());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ChangePasswordCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => fixture.Identity.Verify(
                x => x.ChangePasswordAsync(ChangePasswordCommandHandlerFixture.Subject, "Current-Passw0rd!", "New-Passw0rd!", It.IsAny<CancellationToken>()),
                Times.Once));
    }
}
