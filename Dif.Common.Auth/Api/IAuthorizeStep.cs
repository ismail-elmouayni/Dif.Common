namespace Dif.Common.Auth.Api;

using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.Http;
using OpenIddict.Abstractions;

/// <summary>
/// A step the host adds to the authorization endpoint, for example a consent page for some clients. It runs once the user is signed in and
/// the account is known to be active. Register it with <c>AddScoped&lt;IAuthorizeStep, ...&gt;()</c>.
/// </summary>
public interface IAuthorizeStep
{
    /// <summary>The answer to the request, or null to let the next step, then the standard sign-in, handle it.</summary>
    Task<IResult?> TryHandleAsync(AuthorizeContext context);
}

public sealed record AuthorizeContext(HttpContext Http, OpenIddictRequest Request, AuthUser User);
