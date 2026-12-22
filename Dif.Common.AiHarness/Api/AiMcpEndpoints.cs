using System.Text.Json.Serialization;
using Dif.Common.AiHarness.Application.Mcp.RegisterMcpClient;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Mcp;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.AspNetCore;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// The protocol surface of the external MCP server: the endpoint itself (<c>/mcp</c>, Streamable HTTP, stateless), the protected resource metadata
/// (RFC 9728, root variant) and the limited dynamic client registration (RFC 7591). Mapped only when the external server is enabled.
/// The host's authorization server serves the rest of the OAuth surface.
/// </summary>
public static class AiMcpEndpoints
{
    public const string ProtectedResourceMetadataPath = "/.well-known/oauth-protected-resource";

    private static readonly string[] _bearerMethods = ["header"];
    private static readonly string[] _grantTypes = ["authorization_code", "refresh_token"];
    private static readonly string[] _responseTypes = ["code"];

    /// <summary>Maps the MCP endpoint, the metadata and the registration. Does nothing when <c>Ai:Mcp:Enabled</c> is false: the routes do not exist.</summary>
    public static IEndpointRouteBuilder MapAiMcp(this IEndpointRouteBuilder app)
    {
        var mcp = app.ServiceProvider.GetRequiredService<AiMcpOptions>();
        if (!mcp.Enabled)
        {
            return app;
        }

        var baseUrl = mcp.PublicBaseUrl.TrimEnd('/');
        app.MapMcp(McpProtocol.Path).RequireAuthorization(AiMcpAuthRegistration.McpAccessPolicy);
        app.MapGet(ProtectedResourceMetadataPath, () => Results.Json(new
        {
            resource = McpProtocol.ResourceOf(baseUrl),
            authorization_servers = new[] { baseUrl },
            scopes_supported = Dif.Common.AiHarness.Domain.Mcp.AiMcpScopes.All,
            bearer_methods_supported = _bearerMethods,
        }))
            .AllowAnonymous()
            .ExcludeFromDescription();
        app.MapPost(mcp.RegistrationPath, async Task<IResult> (RegistrationRequest request, IMediator mediator, TimeProvider clock, CancellationToken cancellationToken) =>
            {
                var result = await mediator.SendAsync<RegisterMcpClientCommand, RegisteredMcpClient>(
                    new RegisterMcpClientCommand(request.ClientName ?? string.Empty, request.RedirectUris ?? []),
                    cancellationToken);
                if (result.IsFailed)
                {
                    return Results.Json(
                        new { error = "invalid_client_metadata", error_description = string.Join(" ", result.Errors.Select(error => error.Message)) },
                        statusCode: StatusCodes.Status400BadRequest);
                }

                return Results.Json(
                    new
                    {
                        client_id = result.Value.ClientId,
                        client_id_issued_at = clock.GetUtcNow().ToUnixTimeSeconds(),
                        client_name = result.Value.DisplayName,
                        // The validated, trimmed and de-duplicated URIs that were stored, not the raw request (RFC 7591).
                        redirect_uris = result.Value.RedirectUris,
                        token_endpoint_auth_method = "none",
                        grant_types = _grantTypes,
                        response_types = _responseTypes,
                    },
                    statusCode: StatusCodes.Status201Created);
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
        return app;
    }

    /// <summary>The RFC 7591 request the client sends (only the fields the server uses).</summary>
    public sealed record RegistrationRequest(
        [property: JsonPropertyName("client_name")] string? ClientName,
        [property: JsonPropertyName("redirect_uris")] List<string>? RedirectUris);
}
