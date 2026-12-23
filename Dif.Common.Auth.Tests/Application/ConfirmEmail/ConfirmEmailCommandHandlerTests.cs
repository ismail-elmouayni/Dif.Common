namespace Dif.Common.Auth.Tests.Application.ConfirmEmail;

public class ConfirmEmailCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenTokenIsValid_ShouldSucceed()
    {
        // Arrange
        var fixture = new ConfirmEmailCommandHandlerFixture().WithIdentityResult(Dif.Common.ResultExtensions.ResultExtensions.Success());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ConfirmEmailCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task HandleAsync_WhenTokenIsInvalidOrExpired_ShouldFailWithGenericMessage()
    {
        // Arrange
        var fixture = new ConfirmEmailCommandHandlerFixture().WithIdentityResult(ConfirmEmailCommandHandlerFixture.InvalidLink());
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(ConfirmEmailCommandHandlerFixture.Command("stale"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(ConfirmEmailCommandHandlerFixture.InvalidLinkMessage, result.Errors[0].Message));
    }
}
