namespace Dif.Common.Emailing.Tests.Domain;

using Dif.Common.Emailing.Domain;

/// <summary>Credentials are never sent over a plain connection outside Development.</summary>
public class EmailServerCredentialRuleTests
{
    private const string _validBaseUrl = "https://app.example.test";

    [Fact]
    public void Create_WhenCredentialsWithoutEncryptionOutsideDevelopment_ShouldFailWithInvalidSecurity()
    {
        // Act
        var result = EmailServerSettings.Create("mail.example.test", 25, SmtpSecurity.None, "mailer", "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.InvalidSecurity, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Fact]
    public void Create_WhenCredentialsWithoutEncryptionInDevelopment_ShouldSucceed()
    {
        // Act
        var result = EmailServerSettings.Create("localhost", 1025, SmtpSecurity.None, "mailer", "no-reply@example.test", "http://localhost:5103", isDevelopment: true);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_WhenNoCredentialsWithoutEncryptionOutsideDevelopment_ShouldSucceed()
    {
        // Act
        var result = EmailServerSettings.Create("mail.example.test", 25, SmtpSecurity.None, null, "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Create_WhenCredentialsWithStartTls_ShouldSucceedOutsideDevelopment()
    {
        // Act
        var result = EmailServerSettings.Create("mail.example.test", 587, SmtpSecurity.StartTls, "mailer", "no-reply@example.test", _validBaseUrl, isDevelopment: false);

        // Assert
        Assert.True(result.IsSuccess);
    }
}
