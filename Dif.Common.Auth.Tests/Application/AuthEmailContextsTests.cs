namespace Dif.Common.Auth.Tests.Application;

using Dif.Common.Auth.Application;

public class AuthEmailContextsTests
{
    private const string _baseUrl = "https://app.example.test";

    private readonly AuthEmailOptions _options = new() { LogoPath = "/images/logo.svg" };

    [Fact]
    public void PasswordReset_WhenEmailAndTokenContainReservedCharacters_ShouldEncodeThemInRecoveryUrl()
    {
        // Act
        var result = AuthEmailContexts.PasswordReset(_options, _baseUrl, "a+b@example.test", "x/y+z=", TimeSpan.FromMinutes(60));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(
                "https://app.example.test/password-reset/confirm?email=a%2Bb%40example.test&token=x%2Fy%2Bz%3D",
                result.Value.Values["recovery_url"]));
    }

    [Fact]
    public void PasswordReset_WhenLifetimeIsSixtyMinutes_ShouldExposeValidityFromConfiguration()
    {
        // Act
        var result = AuthEmailContexts.PasswordReset(_options, _baseUrl, "a@example.test", "t", TimeSpan.FromMinutes(60));

        // Assert
        Assert.Equal("60 minutes", result.Value.Values["validity_duration"]);
    }

    [Fact]
    public void AccountCreation_WhenUserIdAndTokenNeedEncoding_ShouldBuildConfirmationUrlFromBaseUrl()
    {
        // Act
        var result = AuthEmailContexts.AccountCreation(_options, _baseUrl, "7f1c", "conf token&x");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("https://app.example.test/confirm-email?userId=7f1c&token=conf%20token%26x", result.Value.Values["confirmation_url"]),
            () => Assert.Equal("https://app.example.test/images/logo.svg", result.Value.Values["logo_url"]));
    }

    [Fact]
    public void PasswordChanged_WhenCalled_ShouldExposeOnlyChangedAtTimestamp()
    {
        // Act
        var result = AuthEmailContexts.PasswordChanged(new DateTimeOffset(2026, 12, 12, 9, 30, 0, TimeSpan.Zero));

        // Assert
        Assert.Multiple(
            () => Assert.Single(result.Value.Values),
            () => Assert.Equal("12/12/2026 09:30 UTC", result.Value.Values["changed_at"]));
    }

    [Fact]
    public void AccountCreation_WhenTheHostHasNoLogo_ShouldExposeOnlyTheConfirmationUrl()
    {
        // Act
        var result = AuthEmailContexts.AccountCreation(new AuthEmailOptions(), _baseUrl, "7f1c", "t");

        // Assert
        Assert.Equal([AuthEmailContexts.ConfirmationUrl], result.Value.Values.Keys);
    }
}
