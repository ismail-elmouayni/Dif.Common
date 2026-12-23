namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;

public class EmailTemplateDefinitionsTests
{
    [Fact]
    public void Add_WhenTemplatesAreDeclared_ShouldKeepTheirOrderAndFindThemById()
    {
        // Act
        var sut = new EmailTemplateDefinitions().Add(Definition("welcome")).Add(Definition("alert"));

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["welcome", "alert"], sut.Select(definition => definition.Id)),
            () => Assert.Equal("alert", sut.Find("alert")?.Id),
            () => Assert.Null(sut.Find("Alert")));
    }

    [Theory]
    [InlineData("welcome", "link")]
    [InlineData(" ", "link")]
    [InlineData("other", "not a key")]
    public void Add_WhenIdentifierOrKeyIsInvalid_ShouldRefuseTheDeclaration(string id, string key)
    {
        // Arrange
        var sut = new EmailTemplateDefinitions().Add(Definition("welcome"));

        // Act
        var error = Record.Exception(() => sut.Add(new EmailTemplateDefinition(id, [key], [], [])));

        // Assert
        Assert.Multiple(
            () => Assert.IsType<ArgumentException>(error),
            () => Assert.Single(sut));
    }

    [Fact]
    public void Create_WhenAMandatoryLinkIsMissingFromTheHtmlBody_ShouldFail()
    {
        // Act
        var result = EmailTemplate.Create(new EmailTemplateDefinitions().Add(Definition("welcome")), "welcome", "Welcome", "Hello", "{{link}}", "<p>Hello</p>", ["link"], 1);

        // Assert
        Assert.True(result.IsFailed);
    }

    private static EmailTemplateDefinition Definition(string id) => new(id, ["link"], [], ["link"]);
}
