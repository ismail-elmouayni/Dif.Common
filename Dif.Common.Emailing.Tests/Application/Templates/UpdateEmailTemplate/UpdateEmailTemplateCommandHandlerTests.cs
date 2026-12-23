namespace Dif.Common.Emailing.Tests.Application.Templates.UpdateEmailTemplate;

using Dif.Common.Emailing.Application.Templates.UpdateEmailTemplate;
using Dif.Common.Emailing.Tests.Support;
using Dif.Common.ResultExtensions.Errors;

public class UpdateEmailTemplateCommandHandlerTests
{
    private const string _text = "Nouveau lien : {{recovery_url}} ({{validity_duration}})";
    private const string _html = "<a href=\"{{recovery_url}}\">Reinitialiser</a> {{validity_duration}}";

    [Fact]
    public async Task HandleAsync_WhenVersionIsCurrent_ShouldPersistNewContentWithNextVersion()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(version: 1), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Version),
            () => Assert.Equal(2, fixture.Template(EmailTemplateIds.PasswordReset).Version),
            () => Assert.Equal("Nouveau sujet", fixture.Template(EmailTemplateIds.PasswordReset).Subject));
    }

    [Fact]
    public async Task HandleAsync_WhenVersionIsStale_ShouldFailWithConflictAndKeepCatalog()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(version: 7), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ConflictError>(result.Errors[0]),
            () => Assert.Equal(1, fixture.Template(EmailTemplateIds.PasswordReset).Version));
    }

    [Fact]
    public async Task HandleAsync_WhenVersionIsMissing_ShouldFailWithVersionRequired()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(version: null), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Equal(1, fixture.Template(EmailTemplateIds.PasswordReset).Version));
    }

    [Fact]
    public async Task HandleAsync_WhenContentRemovesTheLink_ShouldFailValidationAndKeepCatalog()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(version: 1, text: "Sans lien {{validity_duration}}"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Equal(1, fixture.Template(EmailTemplateIds.PasswordReset).Version));
    }

    [Fact]
    public async Task HandleAsync_WhenIdIsUnknown_ShouldFailWithNotFound()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(id: "welcome", version: 1), CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundError>(result.Errors[0]);
    }

    [Fact]
    public async Task HandleAsync_WhenCatalogCannotBeWritten_ShouldFailAndKeepPreviousVersion()
    {
        // Arrange
        var fixture = new EmailingFixture();
        fixture.Catalog.FailWrites = true;
        var sut = fixture.CreateUpdateEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(Command(version: 1), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(1, fixture.Template(EmailTemplateIds.PasswordReset).Version),
            () => Assert.Equal("Reinitialisez votre mot de passe Compta.AI", fixture.Template(EmailTemplateIds.PasswordReset).Subject));
    }

    [Fact]
    public void UpdateEmailTemplateCommand_WhenLogged_ShouldRedactContent()
    {
        // Arrange
        var command = Command(version: 1, text: "secret-body-text");

        // Act
        var text = command.ToString();

        // Assert
        Assert.DoesNotContain("secret-body-text", text);
    }

    private static UpdateEmailTemplateCommand Command(
        int? version,
        string id = EmailTemplateIds.PasswordReset,
        string text = _text) =>
        new(id, version, "Reinitialisation", "Nouveau sujet", text, _html, EmailTemplateIds.MandatoryKeys(EmailTemplateIds.PasswordReset));
}
