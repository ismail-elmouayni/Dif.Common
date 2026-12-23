namespace Dif.Common.Auth.Infrastructure;

using Dif.Common.Auth.Application;
using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Reset-token provider with its own lifetime (<c>Authentication:PasswordReset:TokenLifetimeMinutes</c>). It is a separate named provider, so
/// email-confirmation tokens keep the Identity default lifetime. Tokens are still generated and validated by Identity.
/// </summary>
public sealed class PasswordResetTokenProvider(
    IDataProtectionProvider protection,
    IOptions<PasswordResetOptions> options,
    ILogger<DataProtectorTokenProvider<AuthUser>> logger)
    : DataProtectorTokenProvider<AuthUser>(
        protection,
        Microsoft.Extensions.Options.Options.Create(new DataProtectionTokenProviderOptions
        {
            Name = ProviderName,
            TokenLifespan = options.Value.TokenLifetime,
        }),
        logger)
{
    public const string ProviderName = "PasswordReset";
}
