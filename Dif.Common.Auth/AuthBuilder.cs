namespace Dif.Common.Auth;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

/// <summary>The registration returned by <c>AddAuthServer</c>, which a storage package extends.</summary>
public sealed class AuthBuilder(IServiceCollection services, IdentityBuilder identity, OpenIddictBuilder openIddict)
{
    public IServiceCollection Services { get; } = services;

    public IdentityBuilder Identity { get; } = identity;

    public OpenIddictBuilder OpenIddict { get; } = openIddict;
}
