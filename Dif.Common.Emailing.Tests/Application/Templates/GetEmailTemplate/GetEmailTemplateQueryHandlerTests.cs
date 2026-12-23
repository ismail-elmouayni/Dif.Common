namespace Dif.Common.Emailing.Tests.Application.Templates.GetEmailTemplate;

using Dif.Common.Emailing.Application.Templates.GetEmailTemplate;
using Dif.Common.Emailing.Tests.Support;
using Dif.Common.ResultExtensions.Errors;

public class GetEmailTemplateQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenIdIsKnown_ShouldReturnBodiesAndDeclaredKeys()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateGetEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(new GetEmailTemplateQuery(EmailTemplateIds.PasswordReset), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(EmailTemplateIds.PasswordReset, result.Value.Id),
            () => Assert.Contains("{{recovery_url}}", result.Value.HtmlBody),
            () => Assert.Equal(EmailTemplateIds.MandatoryKeys(EmailTemplateIds.PasswordReset), result.Value.RequiredKeys));
    }

    [Fact]
    public async Task HandleAsync_WhenIdIsUnknown_ShouldFailWithNotFound()
    {
        // Arrange
        var sut = new EmailingFixture().CreateGetEmailTemplateSut();

        // Act
        var result = await sut.HandleAsync(new GetEmailTemplateQuery("welcome"), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }
}
