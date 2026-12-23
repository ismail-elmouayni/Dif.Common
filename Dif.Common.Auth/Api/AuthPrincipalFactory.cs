namespace Dif.Common.Auth.Api;

using System.Security.Claims;
using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

/// <summary>
/// Builds the principal behind issued tokens. Claims include <c>sub</c>, <c>email</c>, <c>role</c> and, with the
/// profile scope, the user's display <c>name</c>.
/// Each claim is destined for the access token; OpenIddict does not add claims to tokens unless told to. <c>email</c> and
/// <c>role</c> and <c>name</c> also go to the identity token when their scope was granted: the Web client builds its signed-in user from the
/// identity token, so without them it would know neither who is signed in nor whether they are a platform admin.
/// </summary>
public static class AuthPrincipalFactory
{
    public static async Task<ClaimsPrincipal> CreateAsync(
        UserManager<AuthUser> users,
        AuthUser user,
        IEnumerable<string> scopes)
    {
        var granted = scopes.ToHashSet(StringComparer.Ordinal);
        var identity = new ClaimsIdentity(
            authenticationType: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            nameType: OpenIddictConstants.Claims.Name,
            roleType: OpenIddictConstants.Claims.Role);

        identity.AddClaim(new Claim(OpenIddictConstants.Claims.Subject, user.Id.ToString())
            .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Email, user.Email)
                .SetDestinations(Destinations(granted, OpenIddictConstants.Scopes.Email)));
        }

        if (granted.Contains(OpenIddictConstants.Scopes.Profile) && !string.IsNullOrWhiteSpace(user.DisplayName))
        {
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Name, user.DisplayName)
                .SetDestinations(Destinations(granted, OpenIddictConstants.Scopes.Profile)));
        }

        foreach (var role in await users.GetRolesAsync(user))
        {
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Role, role)
                .SetDestinations(Destinations(granted, OpenIddictConstants.Scopes.Roles)));
        }

        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(granted);
        return principal;
    }

    /// <summary>Always the access token; the identity token too when the scope that covers the claim was granted.</summary>
    private static string[] Destinations(HashSet<string> granted, string scope) =>
        granted.Contains(scope)
            ? [OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken]
            : [OpenIddictConstants.Destinations.AccessToken];
}
