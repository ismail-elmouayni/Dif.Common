namespace Dif.Common.Auth.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;

/// <summary>
/// Startup seeding: the roles of the host (assigning one to a user stays an operations action) and its client applications. A client is
/// confidential when a secret is configured, otherwise a public PKCE client. The tables must exist: register the migration of the host first.
/// </summary>
public sealed class AuthSeedingService(IServiceScopeFactory scopeFactory, AuthServerOptions options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in options.Roles)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        foreach (var client in options.Clients.Resolve())
        {
            await SeedClientAsync(applications, client, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task SeedClientAsync(IOpenIddictApplicationManager applications, AuthClient client, CancellationToken cancellationToken)
    {
        var existing = await applications.FindByClientIdAsync(client.ClientId, cancellationToken);
        if (existing is not null)
        {
            // The configured redirect URI is the source of truth: a client registered by an earlier run on another port (for example the
            // integration tier, which uses random ports against the same database) is aligned on every start.
            var current = new OpenIddictApplicationDescriptor();
            await applications.PopulateAsync(current, existing, cancellationToken);
            if (current.RedirectUris.Count != 1 || current.RedirectUris.Single() != client.RedirectUri
                || current.PostLogoutRedirectUris.Count != 1 || current.PostLogoutRedirectUris.Single() != client.PostLogoutRedirectUri
                || !current.Permissions.Contains(OpenIddictConstants.Permissions.Endpoints.EndSession)
                || !current.Permissions.Contains(OpenIddictConstants.Permissions.Scopes.Profile))
            {
                current.RedirectUris.Clear();
                current.RedirectUris.Add(client.RedirectUri);
                current.PostLogoutRedirectUris.Clear();
                current.PostLogoutRedirectUris.Add(client.PostLogoutRedirectUri);
                current.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.EndSession);
                current.Permissions.Add(OpenIddictConstants.Permissions.Scopes.Profile);
                await applications.UpdateAsync(existing, current, cancellationToken);
            }

            return;
        }

        var isPublic = string.IsNullOrWhiteSpace(client.Secret);
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = client.ClientId,
            ClientType = isPublic ? OpenIddictConstants.ClientTypes.Public : OpenIddictConstants.ClientTypes.Confidential,
            ClientSecret = isPublic ? null : client.Secret,
            RedirectUris = { client.RedirectUri },
            PostLogoutRedirectUris = { client.PostLogoutRedirectUri },
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.Endpoints.EndSession,
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                OpenIddictConstants.Permissions.ResponseTypes.Code,
                OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.OpenId,
                OpenIddictConstants.Permissions.Scopes.Email,
                OpenIddictConstants.Permissions.Scopes.Profile,
                OpenIddictConstants.Permissions.Scopes.Roles,
                OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.OfflineAccess,
            },
            Requirements = { OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange },
        };
        await applications.CreateAsync(descriptor, cancellationToken);
    }
}
