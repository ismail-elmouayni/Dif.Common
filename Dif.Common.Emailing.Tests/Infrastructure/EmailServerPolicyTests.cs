namespace Dif.Common.Emailing.Tests.Infrastructure;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using Dif.Common.Emailing.Infrastructure;
using Dif.Common.Emailing.Infrastructure.Server;
using Microsoft.Extensions.Options;

public class EmailServerPolicyTests
{
    [Fact]
    public async Task ValidateHostAsync_WhenHostIsNotApproved_ShouldFailWithHostNotAllowed()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true);

        // Act
        var result = await sut.ValidateHostAsync("unlisted.example.test", CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.HostNotAllowed, EmailingErrors.CodeOf(result.Errors[0])));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    [InlineData("::1")]
    public async Task ValidateHostAsync_WhenLoopbackOutsideDevelopment_ShouldFail(string host)
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: false, baselineHost: host);

        // Act
        var result = await sut.ValidateHostAsync(host, CancellationToken.None);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    public async Task ValidateHostAsync_WhenLoopbackInDevelopment_ShouldSucceed(string host)
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true);

        // Act
        var result = await sut.ValidateHostAsync(host, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task ValidateHostAsync_WhenPrivateAddressIsExplicitlyListed_ShouldSucceed()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: false, allowedHosts: ["10.20.30.40"]);

        // Act
        var result = await sut.ValidateHostAsync("10.20.30.40", CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("169.254.169.254")]
    [InlineData("10.0.0.5")]
    [InlineData("192.168.1.10")]
    [InlineData("::ffff:10.0.0.5")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("0.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("100.127.255.254")]
    [InlineData("::")]
    public async Task ValidateHostAsync_WhenUnsafeAddressIsNotListed_ShouldFail(string host)
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: false, baselineHost: host);

        // Act
        var result = await sut.ValidateHostAsync(host, CancellationToken.None);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public async Task ValidateHostAsync_WhenBaselineHostIsPrivateButPrivateHostsAllowed_ShouldSucceed()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: false, baselineHost: "10.0.0.5", allowPrivateHosts: true);

        // Act
        var result = await sut.ValidateHostAsync("10.0.0.5", CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void ValidateRecipient_WhenOperatorOwnAddress_ShouldSucceed()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true);

        // Act
        var result = sut.ValidateRecipient("Operator@Example.Test", "operator@example.test");

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void ValidateRecipient_WhenAddressIsOutsideApprovedDomains_ShouldFailWithoutEchoingIt()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true, recipientDomains: ["approved.example.test"]);

        // Act
        var result = sut.ValidateRecipient("victim@other.example.test", "operator@example.test");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(EmailingErrors.RecipientNotAllowed, EmailingErrors.CodeOf(result.Errors[0])),
            () => Assert.DoesNotContain("victim", result.Errors[0].Message, StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateRecipient_WhenDomainIsApproved_ShouldSucceed()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true, recipientDomains: ["approved.example.test"]);

        // Act
        var result = sut.ValidateRecipient("colleague@approved.example.test", "operator@example.test");

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void ValidateRecipient_WhenAddressIsMalformed_ShouldFail()
    {
        // Arrange
        var sut = CreatePolicy(isDevelopment: true);

        // Act
        var result = sut.ValidateRecipient("not an address", "operator@example.test");

        // Assert
        Assert.True(result.IsFailed);
    }

    private static EmailServerPolicy CreatePolicy(
        bool isDevelopment,
        string baselineHost = "smtp.example.test",
        string[]? allowedHosts = null,
        string[]? recipientDomains = null,
        bool allowPrivateHosts = false) =>
        new(
            Options.Create(new SmtpEmailOptions { Host = baselineHost }),
            new EmailingTestApiOptions
            {
                AllowedHosts = allowedHosts ?? [],
                AllowedRecipientDomains = recipientDomains ?? [],
                AllowPrivateHosts = allowPrivateHosts,
            },
            new FixedEmailingEnvironment(isDevelopment));
}
