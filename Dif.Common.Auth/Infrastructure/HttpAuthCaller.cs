namespace Dif.Common.Auth.Infrastructure;

using System.Security.Claims;
using Dif.Common.Auth.Application;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;
using Microsoft.AspNetCore.Http;
using OpenIddict.Abstractions;

/// <summary>Reads the caller from the authenticated principal of the current request.</summary>
public sealed class HttpAuthCaller(IHttpContextAccessor accessor) : IAuthCaller, ICurrentPrincipalAccessor
{
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? Subject => Find(OpenIddictConstants.Claims.Subject) ?? Find(ClaimTypes.NameIdentifier);

    public string? Email => Find(OpenIddictConstants.Claims.Email);

    public string? AuthorizationId => Find(OpenIddictConstants.Claims.Private.AuthorizationId);

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    private string? Find(string claim) => IsAuthenticated ? Principal?.FindFirst(claim)?.Value : null;
}
