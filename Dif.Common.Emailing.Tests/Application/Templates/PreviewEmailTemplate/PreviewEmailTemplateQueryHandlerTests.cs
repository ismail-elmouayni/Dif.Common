namespace Dif.Common.Emailing.Tests.Application.Templates.PreviewEmailTemplate;

using Dif.Common.Emailing.Application.Templates.PreviewEmailTemplate;
using Dif.Common.Emailing.Tests.Support;
using Dif.Common.ResultExtensions.Errors;

public class PreviewEmailTemplateQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenContextIsComplete_ShouldRenderWithoutChangingTheCatalog()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreatePreviewEmailTemplateSut();
        var values = new Dictionary<string, string>
        {
            ["recovery_url"] = "https://app.example.test/password-reset/confirm?email=a&token=b",
            ["validity_duration"] = "60 minutes",
        };

        // Act
        var result = await sut.HandleAsync(new PreviewEmailTemplateQuery(EmailTemplateIds.PasswordReset, values), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains("60 minutes", result.Value.TextBody),
            () => Assert.Equal(1, fixture.Template(EmailTemplateIds.PasswordReset).Version),
            () => Assert.Empty(fixture.Sent));
    }

    [Fact]
    public async Task HandleAsync_WhenKeyIsMissing_ShouldFailWithValidationError()
    {
        // Arrange
        var sut = new EmailingFixture(isDevelopment: false).CreatePreviewEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(
            new PreviewEmailTemplateQuery(EmailTemplateIds.PasswordReset, new Dictionary<string, string>()),
            CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]));
    }

    [Fact]
    public async Task HandleAsync_WhenLinkIsHttpOutsideDevelopment_ShouldFail()
    {
        // Arrange
        var sut = new EmailingFixture(isDevelopment: false).CreatePreviewEmailTemplateSut();
        var values = new Dictionary<string, string>
        {
            ["recovery_url"] = "http://app.example.test/x",
            ["validity_duration"] = "60 minutes",
        };

        // Act
        var result = await sut.HandleAsync(new PreviewEmailTemplateQuery(EmailTemplateIds.PasswordReset, values), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void PreviewEmailTemplateQuery_WhenLogged_ShouldRedactValues()
    {
        // Arrange
        var query = new PreviewEmailTemplateQuery(EmailTemplateIds.PasswordReset, new Dictionary<string, string> { ["recovery_url"] = "https://secret.example.test/token" });

        // Act
        var text = query.ToString();

        // Assert
        Assert.DoesNotContain("secret.example.test", text);
    }
}
