namespace Dif.Common.Auth.Infrastructure;

using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server;

/// <summary>
/// Refuses code exchange and refresh issuance for a disabled or locked-out account. Runs on every token
/// request, so an existing refresh token stops working as soon as the account is disabled.
/// </summary>
public sealed class RejectInactiveAccountHandler(UserManager<AuthUser> users)
    : IOpenIddictServerHandler<OpenIddictServerEvents.HandleTokenRequestContext>
{
    /// <summary>Below the default order (0), so the handlers a host adds run after this one.</summary>
    public const int Order = -1_000;

    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleTokenRequestContext context)
    {
        var subject = context.Principal?.GetClaim(OpenIddictConstants.Claims.Subject);
        if (string.IsNullOrWhiteSpace(subject) || !Guid.TryParse(subject, out var userId))
        {
            return;
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || user.IsDisabled || await users.IsLockedOutAsync(user))
        {
            context.Reject(
                error: OpenIddictConstants.Errors.InvalidGrant,
                description: "The account is not allowed to obtain new tokens.");
        }
    }
}
