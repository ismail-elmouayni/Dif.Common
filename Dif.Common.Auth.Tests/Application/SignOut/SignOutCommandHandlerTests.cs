namespace Dif.Common.Auth.Tests.Application.SignOut;

using Dif.Common.Auth.Application.SignOut;

public class SignOutCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_ShouldRevokeCallerSubjectExactlyOnce()
    {
        // Arrange
        var fixture = new SignOutCommandHandlerFixture();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new SignOutCommand(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => fixture.Identity.Verify(x => x.SignOutAsync(SignOutCommandHandlerFixture.Subject, It.IsAny<CancellationToken>()), Times.Once));
    }
}
