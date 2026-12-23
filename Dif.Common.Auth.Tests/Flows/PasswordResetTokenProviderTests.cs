namespace Dif.Common.Auth.Tests.Flows;

using System.Reflection;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Domain;
using Dif.Common.Auth.Infrastructure;
using Dif.Common.Auth.TestHost;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

/// <summary>
/// The reset token has its own provider and lifetime. The reset lifetime is 60 minutes from configuration, the email-confirmation
/// provider keeps the Identity default, and a token minted for one purpose is refused for the other.
/// </summary>
[Collection(AuthenticationCollection.Name)]
public class PasswordResetTokenProviderTests(AuthenticationFixture fixture)
{
    private const string _resetPurpose = "ResetPassword";
    private const string _confirmationPurpose = "EmailConfirmation";

    [Fact]
    public void Lifetime_WhenDefaultConfiguration_ShouldBeSixtyMinutesForResetOnly()
    {
        using var scope = fixture.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<PasswordResetTokenProvider>();
        var reset = scope.ServiceProvider.GetRequiredService<IOptions<PasswordResetOptions>>().Value;
        var identity = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;

        Assert.Multiple(
            () => Assert.Equal(TimeSpan.FromMinutes(60), reset.TokenLifetime),
            () => Assert.Equal(TimeSpan.FromMinutes(60), LifespanOf(provider)),
            () => Assert.Equal(PasswordResetTokenProvider.ProviderName, identity.Tokens.PasswordResetTokenProvider));
    }

    [Fact]
    public void Lifetime_WhenEmailConfirmation_ShouldKeepTheIdentityDefaultOfOneDay()
    {
        using var scope = fixture.Services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;
        var defaultProvider = scope.ServiceProvider.GetRequiredService<DataProtectorTokenProvider<AuthUser>>();

        Assert.Multiple(
            () => Assert.NotEqual(PasswordResetTokenProvider.ProviderName, identity.Tokens.EmailConfirmationTokenProvider),
            () => Assert.Equal(TimeSpan.FromDays(1), LifespanOf(defaultProvider)));
    }

    [Fact]
    public async Task Token_WhenIssuedForOneReason_ShouldBeRefusedForTheOther()
    {
        // Arrange
        var email = $"purpose.{Guid.NewGuid():N}@example.test";
        await fixture.RegisterConfirmedAccountAsync(fixture.CreateClient(), email);
        using var scope = fixture.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AuthUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("The account does not exist.");
        var resetToken = await users.GeneratePasswordResetTokenAsync(user);
        var confirmationToken = await users.GenerateEmailConfirmationTokenAsync(user);

        // Act
        var resetOwnPurpose = await users.VerifyUserTokenAsync(user, PasswordResetTokenProvider.ProviderName, _resetPurpose, resetToken);
        var resetAsConfirmation = await users.VerifyUserTokenAsync(user, TokenOptions.DefaultProvider, _confirmationPurpose, resetToken);
        var confirmationAsReset = await users.VerifyUserTokenAsync(user, PasswordResetTokenProvider.ProviderName, _resetPurpose, confirmationToken);

        // Assert
        Assert.Multiple(
            () => Assert.True(resetOwnPurpose),
            () => Assert.False(resetAsConfirmation),
            () => Assert.False(confirmationAsReset));
    }

    /// <summary>
    /// Reads the effective lifetime of a <see cref="DataProtectorTokenProvider{TUser}"/>. The base class keeps its options in a protected member
    /// that the public API does not expose, so the configured value is read from that member.
    /// </summary>
    private static TimeSpan LifespanOf(DataProtectorTokenProvider<AuthUser> provider)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = typeof(DataProtectorTokenProvider<AuthUser>);
        var options = type.GetProperty("Options", flags)?.GetValue(provider)
            ?? type.GetField("Options", flags)?.GetValue(provider)
            ?? throw new InvalidOperationException("The token provider does not expose its options.");
        return ((DataProtectionTokenProviderOptions)options).TokenLifespan;
    }
}
