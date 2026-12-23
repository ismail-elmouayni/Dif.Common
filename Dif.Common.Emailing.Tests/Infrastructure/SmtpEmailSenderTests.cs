namespace Dif.Common.Emailing.Tests.Infrastructure;

using System.Text;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Messaging;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure;
using Dif.Common.Emailing.Infrastructure.Templates;
using Dif.Common.Emailing.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;

public class SmtpEmailSenderTests
{
    private const string _resetLink = "https://app.example.test/password-reset/confirm?email=a%40example.test&token=abc%2B1";

    [Fact]
    public async Task SendAsync_WhenTemplatedResetEmail_ShouldSendMultipartAlternativeFromCatalogWithCorrelationHeader()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        using var server = new FakeSmtpServer();
        var sender = CreateSender(server.Port, directory);
        var message = Reset(_resetLink, correlationId: "corr-123");

        // Act
        var result = await sender.SendAsync(message, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(server.Messages));
        var mime = Parse(server.Messages[0]);
        Assert.Multiple(
            () => Assert.Equal("Reinitialisez votre mot de passe Compta.AI", mime.Subject),
            () => Assert.Equal("corr-123", mime.Headers["X-Correlation-Id"]),
            () => Assert.Equal("Compta.AI", mime.From.Mailboxes.Single().Name),
            () => Assert.IsType<MultipartAlternative>(mime.Body),
            () => Assert.Contains(_resetLink, mime.TextBody, StringComparison.Ordinal),
            () => Assert.Contains("pendant 60 minutes", mime.TextBody, StringComparison.Ordinal),
            () => Assert.Contains("href='" + _resetLink.Replace("&", "&amp;", StringComparison.Ordinal) + "'", mime.HtmlBody, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenCorrelationIdCarriesALineBreak_ShouldRefuseBeforeConnecting()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        using var server = new FakeSmtpServer();
        var sender = CreateSender(server.Port, directory);

        // Act
        var result = await sender.SendAsync(Reset(_resetLink, "x\r\nBcc: attacker@example.test"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(server.Messages));
    }

    [Fact]
    public async Task SendAsync_WhenServerIsUnreachable_ShouldFailWithSanitizedSmtpCode()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        int port;
        using (var closed = new FakeSmtpServer())
        {
            port = closed.Port;
        }

        var sender = CreateSender(port, directory);

        // Act
        var result = await sender.SendAsync(Reset(_resetLink, "corr-1"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.SmtpFailed, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.DoesNotContain("@", result.Errors[0].Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendAsync_WhenCatalogIsInvalid_ShouldFailExplicitlyAndNotSend()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        File.WriteAllText(directory.File(), "{ broken");
        using var server = new FakeSmtpServer();
        var sender = new SmtpEmailSender(
            new StaticServerSettingsProvider(EmailingInfrastructureFactory.LoopbackServer(server.Port)),
            new JsonEmailTemplateCatalog(new EmailCatalogOptions { TemplatesPath = directory.File() }, EmailTemplateIds.Options(), NullLogger<JsonEmailTemplateCatalog>.Instance),
            new FixedEmailingEnvironment(isDevelopment: true),
            EmailTemplateIds.Options(),
            NullLogger<SmtpEmailSender>.Instance);

        // Act
        var result = await sender.SendAsync(Reset(_resetLink, "corr-2"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.CatalogInvalid, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Empty(server.Messages));
    }

    [Fact]
    public async Task SendAsync_WhenComposedWithoutHtml_ShouldSendPlainTextWithoutSenderName()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        using var server = new FakeSmtpServer();
        var sender = CreateSender(server.Port, directory);

        // Act
        var result = await sender.SendAsync(new ComposedEmail("a@example.test", "Welcome", "Hello: https://app.example.test/x"), CancellationToken.None);

        // Assert
        var mime = Parse(server.Messages[0]);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("Welcome", mime.Subject),
            () => Assert.Equal("text/plain", mime.Body?.ContentType.MimeType),
            () => Assert.Contains("Hello: https://app.example.test/x", mime.TextBody, StringComparison.Ordinal),
            () => Assert.True(string.IsNullOrEmpty(mime.From.Mailboxes.Single().Name)));
    }

    [Fact]
    public async Task SendAsync_WhenComposedWithHtmlAndSenderName_ShouldSendBothPartsAndTheName()
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        using var server = new FakeSmtpServer();
        var sender = CreateSender(server.Port, directory);

        // Act
        await sender.SendAsync(new ComposedEmail("a@example.test", "Welcome", "Hello", "<p>Hello</p>", "Sample"), CancellationToken.None);

        // Assert
        var mime = Parse(server.Messages[0]);
        Assert.Multiple(
            () => Assert.IsType<MultipartAlternative>(mime.Body),
            () => Assert.Equal("Sample", mime.From.Mailboxes.Single().Name),
            () => Assert.Contains("<p>Hello</p>", mime.HtmlBody, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("a@example.test", "Welcome\r\nBcc: attacker@example.test", EmailingErrors.SubjectNewline)]
    [InlineData("not an address <", "Welcome", EmailingErrors.RecipientNotAllowed)]
    public async Task SendAsync_WhenComposedEnvelopeIsInvalid_ShouldRefuseBeforeConnecting(string to, string subject, string code)
    {
        // Arrange
        using var directory = new EmailingTestDirectory();
        using var server = new FakeSmtpServer();
        var sender = CreateSender(server.Port, directory);

        // Act
        var result = await sender.SendAsync(new ComposedEmail(to, subject, "Hello"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(code, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Empty(server.Messages));
    }

    private static SmtpEmailSender CreateSender(int port, EmailingTestDirectory directory) =>
        new(
            new StaticServerSettingsProvider(EmailingInfrastructureFactory.LoopbackServer(port)),
            new JsonEmailTemplateCatalog(new EmailCatalogOptions { TemplatesPath = directory.File() }, EmailTemplateIds.Options(), NullLogger<JsonEmailTemplateCatalog>.Instance),
            new FixedEmailingEnvironment(isDevelopment: true),
            EmailTemplateIds.Options(),
            NullLogger<SmtpEmailSender>.Instance);

    private static TemplatedEmail Reset(string link, string correlationId) =>
        new(
            "a@example.test",
            EmailTemplateIds.PasswordReset,
            EmailTemplateExecutionContext.Create(new Dictionary<string, string>
            {
                ["recovery_url"] = link,
                ["validity_duration"] = "60 minutes",
            }).Value,
            correlationId);

    private static MimeMessage Parse(string raw) => MimeMessage.Load(new MemoryStream(Encoding.UTF8.GetBytes(raw)));
}
