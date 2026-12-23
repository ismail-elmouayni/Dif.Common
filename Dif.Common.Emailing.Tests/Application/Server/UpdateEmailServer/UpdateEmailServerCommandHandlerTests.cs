namespace Dif.Common.Emailing.Tests.Application.Server.UpdateEmailServer;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Application.Server.UpdateEmailServer;
using Dif.Common.Emailing.Domain;

public class UpdateEmailServerCommandHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenValid_ShouldStoreEncryptedPasswordAndReturnOverride()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: "new-secret"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("mail.example.test", fixture.Store.Saves[0].Settings.Host),
            () => Assert.Equal("enc(new-secret)", fixture.Store.Saves[0].ProtectedPassword),
            () => Assert.Equal("override", result.Value.Source),
            () => Assert.True(result.Value.HasPassword));
    }

    [Fact]
    public async Task HandleAsync_WhenPasswordOmitted_ShouldPreserveStoredPassword()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(old-secret)");
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: null), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("enc(old-secret)", fixture.Store.Saves[0].ProtectedPassword),
            () => Assert.True(result.Value.HasPassword));
    }

    [Fact]
    public async Task HandleAsync_WhenClearCredentials_ShouldRemoveUserNameAndPassword()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(old-secret)");
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: null, clear: true), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Null(fixture.Store.Saves[0].Settings.UserName),
            () => Assert.Null(fixture.Store.Saves[0].ProtectedPassword),
            () => Assert.False(result.Value.HasPassword),
            () => Assert.False(result.Value.AuthenticationEnabled));
    }

    [Fact]
    public async Task HandleAsync_WhenHostNotAllowed_ShouldFailAndKeepPreviousConfiguration()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Policy.Setup(x => x.ValidateHostAsync("mail.example.test", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FluentResults.Result.Fail(EmailingErrors.Problem(EmailingErrors.HostNotAllowed, "The host is not approved.")));
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: "x"), CancellationToken.None);

        var effective = await fixture.Provider.GetAsync(CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(fixture.Store.Saves),
            () => Assert.Equal(EmailServerSource.Baseline, effective.Value.Source));
    }

    [Fact]
    public async Task HandleAsync_WhenPortOrSecurityInvalid_ShouldFailWithoutSaving()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var badPort = await sut.HandleAsync(Command(password: "x", port: 70000), CancellationToken.None);
        var badSecurity = await sut.HandleAsync(Command(password: "x", secure: "Tls13"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(badPort.IsFailed),
            () => Assert.True(badSecurity.IsFailed),
            () => Assert.Empty(fixture.Store.Saves));
    }

    [Fact]
    public async Task HandleAsync_WhenSaveFails_ShouldReportFailureAndKeepBaseline()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.FailSaves = true;
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: "x"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Null(fixture.Store.Record));
    }

    [Fact]
    public void UpdateEmailServerCommand_WhenLogged_ShouldRedactPassword()
    {
        // Arrange
        var command = Command(password: "very-secret-password");

        // Act
        var text = command.ToString();

        // Assert
        Assert.DoesNotContain("very-secret-password", text);
    }

    [Fact]
    public async Task HandleAsync_WhenHostChangesWithoutPassword_ShouldRefuseAndKeepPreviousConfiguration()
    {
        // Arrange: the stored password belongs to the previous host, so it is not carried over.
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(old-secret)");
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: null, host: "other.example.test"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("password_required", EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Empty(fixture.Store.Saves));
    }

    [Fact]
    public async Task HandleAsync_WhenUserNameChangesWithoutPassword_ShouldRefuseAndSaveNothing()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(old-secret)");
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: null, userName: "other-user"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("password_required", EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Empty(fixture.Store.Saves));
    }

    [Fact]
    public async Task HandleAsync_WhenHostChangesWithPassword_ShouldStoreTheNewPassword()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Store.Record = EmailingFixture.OverrideRecord("enc(old-secret)");
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: "fresh-secret", host: "other.example.test"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("enc(fresh-secret)", fixture.Store.Saves[0].ProtectedPassword));
    }

    [Fact]
    public async Task HandleAsync_WhenCredentialsWithoutEncryptionOutsideDevelopment_ShouldRefuseAndSaveNothing()
    {
        // Arrange
        var fixture = new EmailingFixture(isDevelopment: false);
        var sut = fixture.CreateUpdateEmailServerSut();

        // Act
        var result = await sut.HandleAsync(Command(password: "fresh-secret", port: 25, secure: "None"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidSecurity, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.Empty(fixture.Store.Saves));
    }

    [Fact]
    public async Task HandleAsync_WhenTheHostHasNoSecretProtection_ShouldRefuseThePasswordAndSaveNothing()
    {
        // Arrange
        var fixture = new EmailingFixture().WithoutSecretProtection();
        var logger = EmailingFixture.Logger<UpdateEmailServerCommandHandler>();
        var sut = fixture.CreateUpdateEmailServerSut(logger);

        // Act
        var result = await sut.HandleAsync(Command(password: "fresh-secret"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(EmailingErrors.PasswordProtectionUnavailable, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.DoesNotContain("fresh-secret", result.Errors[0].Message, StringComparison.Ordinal),
            () => Assert.DoesNotContain(logger.Messages, message => message.Contains("fresh-secret", StringComparison.Ordinal)),
            () => Assert.Empty(fixture.Store.Saves));
    }

    private static UpdateEmailServerCommand Command(
        string? password,
        bool clear = false,
        int port = 587,
        string secure = "StartTls",
        string host = "mail.example.test",
        string? userName = "mailer") =>
        new(host, port, secure, userName, password, clear, "no-reply@example.test", "https://app.example.test");
}
