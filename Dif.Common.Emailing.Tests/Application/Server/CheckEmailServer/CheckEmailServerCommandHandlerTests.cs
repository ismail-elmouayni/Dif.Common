namespace Dif.Common.Emailing.Tests.Application.Server.CheckEmailServer;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Server.CheckEmailServer;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Domain;

public class CheckEmailServerCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenHostAllowed_ShouldReturnProbeStepsAndSucceed()
    {
        // Arrange
        var fixture = new EmailingFixture();
        IReadOnlyList<EmailCheckStepResponse> steps = [new("connect", true, null), new("tls", true, null), new("auth", true, null)];
        fixture.Probe.Setup(x => x.CheckAsync(It.IsAny<EffectiveEmailServer>(), It.IsAny<CancellationToken>())).ReturnsAsync(steps);
        var sut = fixture.CreateCheckEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new CheckEmailServerCommand(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(result.Value.Succeeded),
            () => Assert.Equal(3, result.Value.Steps.Count));
    }

    [Fact]
    public async Task HandleAsync_WhenHostNotAllowed_ShouldReportNotAllowedWithoutProbing()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Policy.Setup(x => x.ValidateHostAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FluentResults.Result.Fail(EmailingErrors.Problem(EmailingErrors.HostNotAllowed, "The host is not approved.")));
        var sut = fixture.CreateCheckEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new CheckEmailServerCommand(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.False(result.Value.Succeeded),
            () => Assert.Equal("not_allowed", result.Value.Steps[0].Code),
            () => Assert.DoesNotContain(fixture.Probe.Invocations, invocation => invocation.Method.Name == nameof(IEmailServerProbe.CheckAsync)));
    }

    [Fact]
    public async Task HandleAsync_WhenStoredPasswordUnreadable_ShouldFailExplicitlyWithoutProbing()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("not-an-envelope");
        var sut = fixture.CreateCheckEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new CheckEmailServerCommand(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.PasswordUnreadable, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public async Task HandleAsync_WhenTlsIsSkipped_ShouldStillReportSucceeded()
    {
        // Arrange
        var fixture = new EmailingFixture();
        IReadOnlyList<EmailCheckStepResponse> steps = [new("connect", true, null), new("tls", false, null, Skipped: true), new("auth", true, null)];
        fixture.Probe.Setup(x => x.CheckAsync(It.IsAny<EffectiveEmailServer>(), It.IsAny<CancellationToken>())).ReturnsAsync(steps);
        var sut = fixture.CreateCheckEmailServerSut();

        // Act
        var result = await sut.HandleAsync(new CheckEmailServerCommand(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(result.Value.Succeeded));
    }

    [Fact]
    public async Task HandleAsync_WhenChecked_ShouldLogTheCurrentOperatorSubject()
    {
        // Arrange
        var fixture = new EmailingFixture();
        IReadOnlyList<EmailCheckStepResponse> steps = [new("connect", true, null)];
        fixture.Probe.Setup(x => x.CheckAsync(It.IsAny<EffectiveEmailServer>(), It.IsAny<CancellationToken>())).ReturnsAsync(steps);
        var logger = EmailingFixture.Logger<CheckEmailServerCommandHandler>();
        var sut = fixture.CreateCheckEmailServerSut(logger);

        // Act
        await sut.HandleAsync(new CheckEmailServerCommand(), CancellationToken.None);

        // Assert
        Assert.Contains(logger.Messages, message => message.Contains(EmailingFixture.OperatorSubject, StringComparison.Ordinal));
    }
}
