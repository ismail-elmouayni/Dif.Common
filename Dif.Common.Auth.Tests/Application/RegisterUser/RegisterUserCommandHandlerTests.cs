namespace Dif.Common.Auth.Tests.Application.RegisterUser;

using Dif.Common.Auth.Application.RegisterUser;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;

public class RegisterUserCommandHandlerTests
{
    private readonly RegisterUserCommandHandlerFixture _fixture = new();

    [Fact]
    public async Task HandleAsync_WhenNewEmail_ShouldSendAccountCreationTemplateWithIssuedToken()
    {
        // Arrange
        var sut = _fixture.WithNewAccount().CreateSut();

        // Act
        var result = await sut.HandleAsync(RegisterUserCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(RegisterUserCommandHandler.AcknowledgementMessage, result.Value.Message),
            () => Assert.Single(_fixture.SentConfirmations),
            () => Assert.Equal(EmailTemplateIds.AccountCreation, _fixture.SentConfirmations[0].TemplateId),
            () => Assert.Equal(RegisterUserCommandHandlerFixture.Email, _fixture.SentConfirmations[0].To),
            () => Assert.Equal(
                "https://app.example.test/confirm-email?userId=" + RegisterUserCommandHandlerFixture.UserId + "&token=" + RegisterUserCommandHandlerFixture.ConfirmationToken,
                _fixture.SentConfirmations[0].Context.Values["confirmation_url"]),
            () => Assert.Equal("https://app.example.test/images/logo.svg", _fixture.SentConfirmations[0].Context.Values["logo_url"]));
    }

    [Fact]
    public async Task HandleAsync_WhenEmailAlreadyRegistered_ShouldReturnSameResponseAndSendNothing()
    {
        // Arrange
        var sut = _fixture.WithAlreadyRegisteredAccount().CreateSut();

        // Act
        var result = await sut.HandleAsync(RegisterUserCommandHandlerFixture.Command(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(RegisterUserCommandHandler.AcknowledgementMessage, result.Value.Message),
            () => Assert.Empty(_fixture.SentConfirmations));
    }
}
