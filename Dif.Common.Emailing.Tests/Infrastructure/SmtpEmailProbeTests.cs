namespace Dif.Common.Emailing.Tests.Infrastructure;

using System.Diagnostics;
using Dif.Common.Emailing.Contracts;
using Dif.Common.Emailing.Infrastructure.Server;
using Microsoft.Extensions.Logging.Abstractions;

public class SmtpEmailProbeTests
{
    [Fact]
    public async Task CheckAsync_WhenServerAcceptsWithoutCredentials_ShouldReportEveryStepOk()
    {
        // Arrange
        using var server = new FakeSmtpServer();
        var sut = new SmtpEmailProbe(NullLogger<SmtpEmailProbe>.Instance);

        // Act
        var steps = await sut.CheckAsync(EmailingInfrastructureFactory.LoopbackServer(server.Port), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["connect", "tls", "auth"], steps.Select(step => step.Name).ToList()),
            () => Assert.True(steps.Single(step => step.Name == "connect").Ok),
            () => Assert.True(steps.Single(step => step.Name == "auth").Ok),
            () => Assert.Empty(server.Messages));
    }

    [Fact]
    public async Task CheckAsync_WhenSecureSocketIsNone_ShouldReportTlsAsSkippedNotAsOk()
    {
        // Arrange: a plain connection has no TLS step to prove, so reporting it as ok would overstate the check.
        using var server = new FakeSmtpServer();
        var sut = new SmtpEmailProbe(NullLogger<SmtpEmailProbe>.Instance);

        // Act
        var steps = await sut.CheckAsync(EmailingInfrastructureFactory.LoopbackServer(server.Port), CancellationToken.None);
        var tls = steps.Single(step => step.Name == "tls");

        // Assert
        Assert.Multiple(
            () => Assert.True(tls.Skipped),
            () => Assert.False(tls.Ok),
            () => Assert.Null(tls.Code));
    }

    [Fact]
    public async Task CheckAsync_WhenCredentialsAreRejected_ShouldReportAuthFailedWithoutServerText()
    {
        // Arrange
        using var server = new FakeSmtpServer(userName: "mailer", password: "right-secret");
        var sut = new SmtpEmailProbe(NullLogger<SmtpEmailProbe>.Instance);

        // Act
        var steps = await sut.CheckAsync(EmailingInfrastructureFactory.LoopbackServer(server.Port, "mailer", "wrong-secret"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("auth_failed", steps.Single(step => step.Name == "auth").Code),
            () => Assert.DoesNotContain("wrong-secret", string.Join(' ', steps.Select(step => step.Code)), StringComparison.Ordinal),
            () => Assert.DoesNotContain(steps, step => step.Code is not null && step.Code.Contains("535", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task CheckAsync_WhenNothingListens_ShouldReportConnectionFailed()
    {
        // Arrange
        int port;
        using (var closed = new FakeSmtpServer())
        {
            port = closed.Port;
        }

        var sut = new SmtpEmailProbe(NullLogger<SmtpEmailProbe>.Instance);

        // Act
        var steps = await sut.CheckAsync(EmailingInfrastructureFactory.LoopbackServer(port), CancellationToken.None);

        // Assert
        Assert.Equal(EmailCheckCode.ConnectionFailed, steps.Single().Code);
    }

    [Fact]
    public async Task CheckAsync_WhenServerNeverAnswers_ShouldStopAtTheTimeout()
    {
        // Arrange
        using var server = new FakeSmtpServer(silent: true);
        var sut = new SmtpEmailProbe(NullLogger<SmtpEmailProbe>.Instance, TimeSpan.FromMilliseconds(300));
        var clock = Stopwatch.StartNew();

        // Act
        var steps = await sut.CheckAsync(EmailingInfrastructureFactory.LoopbackServer(server.Port), CancellationToken.None);
        clock.Stop();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(EmailCheckCode.Timeout, steps.Single().Code),
            () => Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5)));
    }

    /// <summary>Codes asserted by name; the real codes are the sanitized values in the contract.</summary>
    private static class EmailCheckCode
    {
        public const string ConnectionFailed = "connection_failed";
        public const string Timeout = "timeout";
    }
}
