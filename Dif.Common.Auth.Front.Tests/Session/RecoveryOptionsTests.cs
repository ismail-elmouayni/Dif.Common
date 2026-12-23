namespace Dif.Common.Auth.Front.Tests.Session;

using Dif.Common.Auth.Web.Session;
using FluentAssertions;

/// <summary>
/// <c>Recovery:SignInUrl</c>: the sign-in link comes from configuration and only a local path or an
/// absolute http(s) URL is accepted, so a typo cannot send users to another scheme or a protocol-relative target.
/// </summary>
public class RecoveryOptionsTests
{
    [Fact]
    public void Default_IsTheWebChallengeEndpoint()
    {
        new RecoveryOptions().SignInUrl.Should().Be("/Account/Login");
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("https://auth.example.test/Account/Login")]
    [InlineData("http://localhost:5000/connect/authorize")]
    public void IsValidSignInUrl_WhenLocalPathOrHttpUrl_ReturnsTrue(string value)
    {
        RecoveryOptions.IsValidSignInUrl(value).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Account/Login")]
    [InlineData("//evil.example.test/Account/Login")]
    [InlineData("/\\evil.example.test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://auth.example.test/Account/Login")]
    public void IsValidSignInUrl_WhenNotALocalPathOrHttpUrl_ReturnsFalse(string? value)
    {
        RecoveryOptions.IsValidSignInUrl(value).Should().BeFalse();
    }
}
