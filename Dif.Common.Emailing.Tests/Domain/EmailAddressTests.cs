namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;

public class EmailAddressTests
{
    [Fact]
    public void Normalize_WhenAddressIsValid_ShouldTrimAndLowerCase()
    {
        // Act
        var result = EmailAddress.Normalize("  Someone@Example.Test ");

        // Assert
        Assert.Equal("someone@example.test", result.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-at.example.test")]
    [InlineData("a@b@example.test")]
    [InlineData("a b@example.test")]
    [InlineData("a@localhost")]
    [InlineData("a@.test")]
    [InlineData("a@example.")]
    [InlineData("@example.test")]
    [InlineData("a@")]
    public void Normalize_WhenAddressIsMalformed_ShouldFailOnThePropertyWithoutEchoingIt(string? value)
    {
        // Act
        var result = EmailAddress.Normalize(value, "FromAddress");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("A valid email address is required.", result.Errors[0].Message),
            () => Assert.Equal("FromAddress", result.Errors[0].Metadata["PropertyName"]));
    }

    [Theory]
    [InlineData(EmailAddress.MaxLength, true)]
    [InlineData(EmailAddress.MaxLength + 1, false)]
    public void Normalize_WhenLengthIsAtTheLimit_ShouldAcceptOnlyUpToTheMaximum(int length, bool accepted)
    {
        // Act
        var result = EmailAddress.Normalize(new string('a', length - "@example.test".Length) + "@example.test");

        // Assert
        Assert.Equal(accepted, result.IsSuccess);
    }
}
