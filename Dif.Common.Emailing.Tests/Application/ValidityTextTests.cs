namespace Dif.Common.Emailing.Tests.Application;

using Dif.Common.Emailing.Application;

public class ValidityTextTests
{
    [Theory]
    [InlineData(1440, "1 jour")]
    [InlineData(2880, "2 jours")]
    [InlineData(1, "1 minute")]
    [InlineData(90, "90 minutes")]
    public void Format_WhenDurationIsGiven_ShouldUseFrenchDurationWords(int minutes, string expected)
    {
        // Act
        var text = ValidityText.Format(TimeSpan.FromMinutes(minutes));

        // Assert
        Assert.Equal(expected, text);
    }
}
