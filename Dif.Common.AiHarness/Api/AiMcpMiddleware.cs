using System.Text.Json;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Mcp;
using Dif.Common.UseCaseHandling.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// Checks the transport of every MCP request and establishes its identity. The transport guard refuses a request with the wrong host, origin or scheme.
/// A request without a valid MCP token is answered with the challenge (401). The connection is then loaded by the identifier the token carries, and it
/// must belong to the token's subject: the user and the tenant come from that row, never from the request. An inactive connection is refused at every
/// method except <c>tools/call</c>, so that the executor returns the structured refusal. A member who has left the tenant, or a disabled user, revokes
/// the connection (MemberRemoved) and the call gets the <c>company_access_lost</c> refusal code. A body longer than the argument limit plus the JSON-RPC
/// envelope is refused with 413 before it is parsed.
/// </summary>
public sealed class AiMcpRequestContextMiddleware(RequestDelegate next, AiMcpOptions options, AiLimitsOptions limits)
{
    private const string _toolsCall = "tools/call";

    /// <summary>The JSON-RPC envelope (method, id, protocol fields) allowed on top of the tool arguments.</summary>
    private const int _envelopeAllowanceBytes = 16 * 1024;

    public async Task InvokeAsync(HttpContext http)
    {
        if (!http.Request.Path.StartsWithSegments(McpProtocol.Path, StringComparison.OrdinalIgnoreCase))
        {
            await next(http);
            return;
        }

        if (!TransportAllowed(http.Request))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var claim = http.User.Identity?.IsAuthenticated == true ? http.User.FindFirst(McpProtocol.ConnectionClaim)?.Value : null;
        var subject = http.User.FindFirst(AiMcpClaims.Subject)?.Value;
        if (claim is null || subject is null || !Guid.TryParse(claim, out var connectionId))
        {
            // Not an MCP token (a host token, none, or a malformed one): the challenge with the protected resource metadata.
            Unauthorized(http);
            return;
        }

        var services = http.RequestServices;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var connection = await services.GetRequiredService<IAiMcpConnectionStore>().FindAsync(connectionId, http.RequestAborted);
        var host = services.GetRequiredService<IAiHostContext>();
        if (connection is null || await host.ResolveUserIdAsync(http.RequestAborted) != connection.UserId)
        {
            Unauthorized(http);
            return;
        }

        if (!await BufferBodyAsync(http, limits.MaxArgumentBytes + _envelopeAllowanceBytes))
        {
            http.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }

        var method = await JsonRpcMethodAsync(http);
        var active = connection.IsActive(now);
        if (!active && method != _toolsCall)
        {
            Unauthorized(http);
            return;
        }

        var membership = await services.GetRequiredService<IAiMembership>().FindActiveMemberRightsAsync(subject, connection.TenantId, http.RequestAborted);
        var holds = membership is not null;
        if (!holds && active)
        {
            // The member has left the tenant or is disabled: the connection ends here, and the next call is refused.
            connection.Revoke(AiMcpRevocationReason.MemberRemoved, now);
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(http.RequestAborted);
        }

        if (!holds && method != _toolsCall)
        {
            Unauthorized(http);
            return;
        }

        if (holds)
        {
            await host.EstablishTenantAsync(connection.TenantId, http.RequestAborted);
        }

        // The identity comes from the connection row only; the executor and the handlers read it from here.
        services.GetRequiredService<McpCallIdentity>().Establish(
            connection.UserId,
            subject,
            connection.TenantId,
            connection.Id,
            connection.DeclaredClientName,
            connection.GrantedScopes);
        await next(http);
    }

    /// <summary>The host must be the public host, the origin (when sent) an allowed one, and HTTPS when required (anti-rebinding).</summary>
    private bool TransportAllowed(HttpRequest request)
    {
        if (options.RequireHttps && !request.IsHttps)
        {
            return false;
        }

        var publicUri = Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var parsed) ? parsed : null;
        if (publicUri is not null && !string.Equals(request.Host.Value, publicUri.Authority, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (request.Headers.Origin.Count > 0)
        {
            var origin = request.Headers.Origin.ToString().TrimEnd('/');
            var ownOrigin = publicUri is not null && string.Equals(origin, publicUri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
            if (!ownOrigin && !options.AllowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Buffers a POST body up to <paramref name="limit"/> bytes and puts the buffer back as the request body for the next middleware. False when the body
    /// is longer (declared or read); nothing beyond the limit is kept.
    /// </summary>
    private static async Task<bool> BufferBodyAsync(HttpContext http, int limit)
    {
        if (!HttpMethods.IsPost(http.Request.Method))
        {
            return true;
        }

        if (http.Request.ContentLength is long declared && declared > limit)
        {
            return false;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8 * 1024];
        int read;
        while ((read = await http.Request.Body.ReadAsync(chunk, http.RequestAborted)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                return false;
            }

            buffer.Write(chunk, 0, read);
        }

        http.Request.Body = new MemoryStream(buffer.ToArray());
        return true;
    }

    /// <summary>The method of the JSON-RPC request, read from a buffered body; null for a stream, a batch or any other request.</summary>
    private static async Task<string?> JsonRpcMethodAsync(HttpContext http)
    {
        if (!HttpMethods.IsPost(http.Request.Method) || http.Request.ContentLength is 0)
        {
            return null;
        }

        http.Request.EnableBuffering();
        try
        {
            using var document = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: http.RequestAborted);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("method", out var method)
                && method.ValueKind == JsonValueKind.String
                    ? method.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            http.Request.Body.Position = 0;
        }
    }

    private void Unauthorized(HttpContext http)
    {
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        http.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\", resource_metadata=\"" + options.PublicBaseUrl.TrimEnd('/') + AiMcpEndpoints.ProtectedResourceMetadataPath + "\"";
    }
}

/// <summary>An MCP token is valid for the MCP endpoint only. Anywhere else a request that carries an MCP token is refused with 403.</summary>
public sealed class AiMcpTokenIsolationMiddleware(RequestDelegate next, AiMcpAuthOptions auth)
{
    public async Task InvokeAsync(HttpContext http)
    {
        if (IsMcpOrExempt(http.Request.Path)
            || http.User.Identity?.IsAuthenticated != true
            || http.User.FindFirst(McpProtocol.ConnectionClaim) is null)
        {
            await next(http);
            return;
        }

        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        http.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
    }

    private bool IsMcpOrExempt(PathString path) =>
        path.StartsWithSegments(McpProtocol.Path, StringComparison.OrdinalIgnoreCase)
        || auth.IsolationExemptPathPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Middleware registration of the external MCP server: the request context is inert when the server is disabled, the token isolation is not.</summary>
public static class AiMcpMiddlewareExtensions
{
    /// <summary>
    /// Runs after <c>UseAuthentication</c>: the transport guard and the identity of MCP requests (only when the server is enabled), then the token
    /// isolation for every other route, installed whether or not the server is enabled: an MCP token is refused everywhere outside the MCP endpoint.
    /// </summary>
    public static IApplicationBuilder UseAiMcpSecurity(this IApplicationBuilder app, bool enabled)
    {
        if (enabled)
        {
            app.UseMiddleware<AiMcpRequestContextMiddleware>();
        }

        app.UseMiddleware<AiMcpTokenIsolationMiddleware>();
        return app;
    }
}
