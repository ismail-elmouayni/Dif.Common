namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;

public class EmailServerSettingsTests
{
    private const string _validBaseUrl = "https://app.example.test";

    [Fact]
    public void Create_WhenValid_ShouldKeepEffectiveValues()
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, "mailer", "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("smtp.example.test", result.Value.Host),
            () => Assert.Equal(587, result.Value.Port),
            () => Assert.Equal(SmtpSecurity.StartTls, result.Value.Security),
            () => Assert.Equal("mailer", result.Value.UserName),
            () => Assert.Equal("no-reply@example.test", result.Value.FromAddress));
    }

    [Theory]
    [InlineData("")]
    [InlineData("smtp://mail.example.test")]
    [InlineData("mail.example.test/path")]
    [InlineData("mail example.test")]
    [InlineData("mail.example.test\r\nRCPT")]
    public void Create_WhenHostIsNotAPlainHostname_ShouldFailWithInvalidHost(string host)
    {
        // Act
        var result = EmailServerSettings.Create(host, 587, SmtpSecurity.StartTls, null, "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidHost, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    [InlineData(-1)]
    public void Create_WhenPortOutOfRange_ShouldFailWithInvalidPort(int port)
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", port, SmtpSecurity.StartTls, null, "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidPort, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenSecurityIsNotDefined_ShouldFailWithInvalidSecurity()
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", 587, (SmtpSecurity)99, null, "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidSecurity, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenFromAddressIsInvalid_ShouldFailWithInvalidFromAddress()
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, null, "not-an-address", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidFromAddress, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenPublicBaseUrlIsHttpOutsideDevelopment_ShouldFailWithInvalidPublicBaseUrl()
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, null, "no-reply@example.test", "http://app.example.test", isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidPublicBaseUrl, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenPublicBaseUrlIsHttpInDevelopment_ShouldSucceed()
    {
        // Act
        var result = EmailServerSettings.Create("localhost", 1025, SmtpSecurity.None, null, "no-reply@example.test", "http://localhost:5103", isDevelopment: true);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_WhenPublicBaseUrlHasQueryOrPath_ShouldFailWithInvalidPublicBaseUrl()
    {
        // Act
        var result = EmailServerSettings.Create("smtp.example.test", 587, SmtpSecurity.StartTls, null, "no-reply@example.test", "https://app.example.test/?x=1", isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidPublicBaseUrl, EmailingErrors.CodeOf(result.Errors[0])));
    }
}
