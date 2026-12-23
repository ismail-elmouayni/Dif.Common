namespace Dif.Common.Auth.Tests.Application.RequestPasswordReset;

using Dif.Common.Auth.Application.RequestPasswordReset;
using Dif.Common.Auth.TestHost;
using Dif.Common.Emailing.Domain;

public class RequestPasswordResetCommandHandlerTests
{
    private const string _ack = "Si cette adresse correspond a un compte eligible, vous recevrez un e-mail contenant les instructions de reinitialisation.";

    [Fact]
    public async Task HandleAsync_WhenAccountIsEligible_ShouldQueueExactlyOneResetEmailToRegisteredAddress()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message),
            () => Assert.Single(fixture.Queue.Accepted),
            () => Assert.Equal(RequestPasswordResetCommandHandlerFixture.Email, fixture.Queue.Accepted[0].To),
            () => Assert.Equal(EmailTemplateIds.PasswordReset, fixture.Queue.Accepted[0].TemplateId));
    }

    [Fact]
    public async Task HandleAsync_WhenAddressIsUnknownOrNotEligible_ShouldReturnSameAcknowledgementAndQueueNothing()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithUnknownEmail();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand("nobody@example.test"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message),
            () => Assert.Empty(fixture.Queue.Accepted));
    }

    [Fact]
    public async Task HandleAsync_WhenEligibleAndUnknownAddressesAreCompared_ShouldReturnIdenticalResponses()
    {
        // Arrange
        var found = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var unknown = new RequestPasswordResetCommandHandlerFixture().WithUnknownEmail();

        // Act
        var foundResult = await found.CreateSut().HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);
        var unknownResult = await unknown.CreateSut().HandleAsync(new RequestPasswordResetCommand("nobody@example.test"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(foundResult.Value, unknownResult.Value),
            () => Assert.Equal(foundResult.IsSuccess, unknownResult.IsSuccess));
    }

    [Fact]
    public async Task HandleAsync_WhenEmailIsSyntacticallyInvalid_ShouldAcknowledgeWithoutLookupOrSend()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand("not an address"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message),
            () => Assert.Empty(fixture.Queue.Accepted),
            () => Assert.Empty(fixture.ThrottleKeys));
    }

    [Fact]
    public async Task HandleAsync_WhenThrottled_ShouldReturnSameAcknowledgementAndSendNothing()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount().WithThrottle(allowed: false);
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message),
            () => Assert.Empty(fixture.Queue.Accepted));
    }

    [Fact]
    public async Task HandleAsync_WhenAddressIsGivenInAnyCase_ShouldThrottleOnTheNormalizedAddress()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(new RequestPasswordResetCommand("  Known.Person@Example.Test "), CancellationToken.None);

        // Assert
        Assert.Equal(["known.person@example.test"], fixture.ThrottleKeys);
    }

    [Fact]
    public async Task HandleAsync_WhenEmailQueued_ShouldBuildLinkFromConfiguredBaseUrlWithEncodedValues()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Equal(
            "https://app.example.test/password-reset/confirm?email=known.person%40example.test&token=x%2Fy%2Bz%3Dreset",
            fixture.Queue.Accepted[0].Context.Values["recovery_url"]);
    }

    [Fact]
    public async Task HandleAsync_WhenEmailQueued_ShouldExposeValidityFromConfiguredLifetime()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        fixture.Options.TokenLifetimeMinutes = 60;
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Equal("60 minutes", fixture.Queue.Accepted[0].Context.Values["validity_duration"]);
    }

    [Fact]
    public async Task HandleAsync_WhenSettingsCannotBeRead_ShouldStillAcknowledgeAndLogWithoutSecrets()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount().WithSettingsUnavailable();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message),
            () => Assert.Empty(fixture.Queue.Accepted),
            () => Assert.Contains(fixture.Logger.Messages, line => line.Contains("settings_unavailable", StringComparison.Ordinal)),
            () => Assert.DoesNotContain(fixture.Logger.Messages, line => LeaksSecrets(line)));
    }

    [Fact]
    public async Task HandleAsync_WhenQueueRejectsMessage_ShouldStillAcknowledge()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount().WithQueueRejecting();
        var sut = fixture.CreateSut();

        // Act
        var result = await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_ack, result.Value.Message));
    }

    [Fact]
    public async Task HandleAsync_WhenRequestSucceeds_ShouldLogOutcomeWithoutAddressTokenOrUrl()
    {
        // Arrange
        var fixture = new RequestPasswordResetCommandHandlerFixture().WithFoundAccount();
        var sut = fixture.CreateSut();

        // Act
        await sut.HandleAsync(new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.NotEmpty(fixture.Logger.Messages),
            () => Assert.DoesNotContain(fixture.Logger.Messages, line => LeaksSecrets(line)),
            () => Assert.Contains(fixture.Logger.Messages, line => line.Contains(RequestPasswordResetCommandHandlerFixture.UserId, StringComparison.Ordinal)));
    }

    [Fact]
    public void ToString_WhenCommandIsLogged_ShouldRedactTheAddress()
    {
        // Arrange
        var command = new RequestPasswordResetCommand(RequestPasswordResetCommandHandlerFixture.Email);

        // Act
        var text = command.ToString();

        // Assert
        Assert.DoesNotContain(RequestPasswordResetCommandHandlerFixture.Email, text);
    }

    private static bool LeaksSecrets(string line) =>
        line.Contains('@')
        || line.Contains(RequestPasswordResetCommandHandlerFixture.ResetToken, StringComparison.Ordinal)
        || line.Contains("http", StringComparison.OrdinalIgnoreCase);
}
