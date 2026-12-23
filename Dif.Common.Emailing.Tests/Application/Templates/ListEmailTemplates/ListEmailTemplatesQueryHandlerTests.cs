namespace Dif.Common.Emailing.Tests.Application.Templates.ListEmailTemplates;

using Dif.Common.Emailing.Application.Templates.ListEmailTemplates;
using Dif.Common.Emailing.Tests.Support;

public class ListEmailTemplatesQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenCalled_ShouldReturnTheThreeSupportedTemplatesInOrder()
    {
        // Arrange
        var fixture = new EmailingFixture();
        var sut = fixture.CreateListEmailTemplatesSut();

        // Act
        var result = await sut.HandleAsync(new ListEmailTemplatesQuery(), CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(EmailTemplateIds.All, result.Value.Select(template => template.Id).ToList()),
            () => Assert.All(result.Value, template => Assert.Equal(1, template.Version)));
    }
}
