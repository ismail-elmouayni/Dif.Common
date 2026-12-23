namespace Dif.Common.Auth.Front.Tests.Session;

using System.Security.Claims;
using Dif.Common.Auth.Client.Session;
using Dif.Common.Auth.Front.Tests.Support;
using Dif.Common.Auth.Web.Session;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;

public sealed class CircuitTokenProviderFixture
{
    public static readonly AccessTokens Tokens = new("access", "refresh", new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero));

    public static CircuitTokenProvider ForRequest(bool authenticated)
    {
        var context = new DefaultHttpContext
        {
            User = authenticated ? Principal() : new ClaimsPrincipal(new ClaimsIdentity()),
        };
        return new CircuitTokenProvider(new UnavailableAuthenticationStateProvider(), new HttpContextAccessor { HttpContext = context });
    }

    public static CircuitTokenProvider ForCircuit() => new(new FixedAuthenticationStateProvider(Principal()), new HttpContextAccessor());

    private static ClaimsPrincipal Principal() => new(new ClaimsIdentity(CircuitTokenProvider.ToClaims(Tokens), "test"));

    private sealed class UnavailableAuthenticationStateProvider : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => throw new InvalidOperationException("No circuit.");
    }
}
