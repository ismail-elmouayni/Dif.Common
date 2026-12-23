namespace Dif.Common.Emailing.Tests.Application.Server.SendTestEmail;

using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Application.Server.SendTestEmail;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Tests.Support;
using Dif.Common.ResultExtensions.Errors;

public class SendTestEmailCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenRecipientIsTheOperator_ShouldSubmitOneSyntheticMessageWithCorrelationId()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        var result = await sut.HandleAsync(new SendTestEmailCommand(EmailingFixture.OperatorEmail, null), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(fixture.Sent),
            () => Assert.Equal(EmailTemplateIds.PasswordReset, fixture.Sent[0].TemplateId),
            () => Assert.Equal(result.Value.CorrelationId, fixture.Sent[0].CorrelationId),
            () => Assert.False(string.IsNullOrWhiteSpace(result.Value.CorrelationId)),
            () => Assert.Contains("does not confirm delivery to a mailbox", result.Value.Message));
    }

    [Fact]
    public async Task HandleAsync_WhenRecipientIsGivenInMixedCase_ShouldSendToTheNormalizedAddress()
    {
        // Arrange: the message goes to the address the policy validated, not to the raw input.
        var fixture = new EmailingFixture();
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        var result = await sut.HandleAsync(new SendTestEmailCommand("Operator@Example.Test", null), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(fixture.Sent),
            () => Assert.Equal(EmailingFixture.OperatorEmail, fixture.Sent[0].To));
    }

    [Fact]
    public async Task HandleAsync_WhenTemplateIsSelected_ShouldUseSyntheticLinksNotRealTokens()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        await sut.HandleAsync(new SendTestEmailCommand(EmailingFixture.OperatorEmail, EmailTemplateIds.AccountCreation), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(EmailTemplateIds.AccountCreation, fixture.Sent[0].TemplateId),
            () => Assert.Equal(["confirmation_url"], fixture.Sent[0].Context.Values.Keys),
            () => Assert.StartsWith("https://example.invalid/", fixture.Sent[0].Context.Values["confirmation_url"], StringComparison.Ordinal));
    }

    [Fact]
    public async Task HandleAsync_WhenRecipientIsNotApproved_ShouldFailAndSendNothing()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        var result = await sut.HandleAsync(new SendTestEmailCommand("victim@other.example.test", null), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(fixture.Sent));
    }

    [Fact]
    public async Task HandleAsync_WhenTemplateIsUnknown_ShouldFailWithNotFoundAndSendNothing()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        var result = await sut.HandleAsync(new SendTestEmailCommand(EmailingFixture.OperatorEmail, "welcome"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.Empty(fixture.Sent));
    }

    [Fact]
    public async Task HandleAsync_WhenSubmissionFails_ShouldReportTheFailure()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Sender.Setup(x => x.SendAsync(It.IsAny<TemplatedEmail>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FluentResults.Result.Fail(EmailingErrors.Problem(EmailingErrors.PasswordUnreadable, "The stored SMTP password cannot be read.")));
        var sut = fixture.CreateSendTestEmailSut();

        // Act
        var result = await sut.HandleAsync(new SendTestEmailCommand(EmailingFixture.OperatorEmail, null), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void SendTestEmailCommand_WhenLogged_ShouldRedactRecipient()
    {
        // Arrange
        var command = new SendTestEmailCommand(EmailingFixture.OperatorEmail, null);

        // Act
        var text = command.ToString();

        // Assert
        Assert.DoesNotContain(EmailingFixture.OperatorEmail, text);
    }
}
