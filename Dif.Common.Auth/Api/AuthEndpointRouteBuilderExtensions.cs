namespace Dif.Common.Auth.Api;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

public static class AuthEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the account routes (<c>/auth/*</c>), the sign-in page and the authorization and sign-out endpoints. The host calls
    /// <c>UseAuthentication</c>, <c>UseAuthorization</c> and <c>UseAntiforgery</c>, and applies <see cref="AuthRateLimits"/>.
    /// </summary>
    public static IEndpointRouteBuilder MapAuthServer(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapAccountEndpoints(app.ServiceProvider.GetRequiredService<AuthServerOptions>());
        app.MapConnectEndpoints();
        return app;
    }
}
