namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;

public class EmailTemplateExecutionContextTests
{
    [Fact]
    public void Create_WhenKeyIsBlank_ShouldFailWithKeyInvalid()
    {
        // Act
        var result = EmailTemplateExecutionContext.Create(new Dictionary<string, string> { [" "] = "value" });

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.KeyInvalid, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenKeysDifferOnlyByCase_ShouldKeepBothEntries()
    {
        // Act
        var result = EmailTemplateExecutionContext.Create(new Dictionary<string, string>
        {
            ["recovery_url"] = "https://a.example.test",
            ["Recovery_Url"] = "https://b.example.test",
        });

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Values.Count),
            () => Assert.Equal("https://b.example.test", result.Value.Values["Recovery_Url"]));
    }

    [Fact]
    public void Create_WhenSourceDictionaryChanges_ShouldNotAffectContext()
    {
        // Arrange
        var source = new Dictionary<string, string> { ["changed_at"] = "01/01/2026" };
        var context = EmailTemplateExecutionContext.Create(source).Value;

        // Act
        source["changed_at"] = "02/02/2026";

        // Assert
        Assert.Equal("01/01/2026", context.Values["changed_at"]);
    }
}
