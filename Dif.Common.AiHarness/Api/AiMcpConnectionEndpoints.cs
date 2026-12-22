using Dif.Common.AiHarness.Application.Mcp.GetMcpServerInfo;
using Dif.Common.AiHarness.Application.Mcp.ListMcpConnections;
using Dif.Common.AiHarness.Application.Mcp.RevokeMcpConnection;

using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.UseCaseHandling.Pipeline;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Dif.Common.AiHarness.Api;

/// <summary>
/// The caller's external MCP connections: the server information (no secret), the list of the caller's connections (never a token), and the revocation
/// of one of them, effective on its next call.
/// </summary>
public static class AiMcpConnectionEndpoints
{
    public static IEndpointRouteBuilder MapAiMcpConnectionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/ai/mcp/info", (IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync<GetMcpServerInfoQuery, McpServerInfoResponse>(mediator, new GetMcpServerInfoQuery(), ct))
           .RequireAuthorization().WithName("GetMcpServerInfo").WithTags("Ai")
           .WithSummary("Public information of the external MCP server: its address, its scopes and its limits. No secret.");

        app.MapGet("/ai/mcp/connections", (IMediator mediator, CancellationToken ct, int page = 1, int pageSize = 20) =>
                AiEndpointSupport.SendAsync<ListMcpConnectionsQuery, AiPagedResponse<McpConnectionResponse>>(
                    mediator, new ListMcpConnectionsQuery(null, page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize), ct))
           .RequireAuthorization().WithName("ListMcpConnections").WithTags("Ai")
           .WithSummary("The caller's external MCP connections, paged. Never a token.");

        app.MapDelete("/ai/mcp/connections/{connectionId:guid}", (Guid connectionId, IMediator mediator, CancellationToken ct) =>
                AiEndpointSupport.SendAsync(mediator, new RevokeMcpConnectionCommand(connectionId), ct))
           .RequireAuthorization().WithName("RevokeMcpConnection").WithTags("Ai")
           .WithSummary("Revoke one of the caller's external MCP connections; its next call is refused");

        return app;
    }
}
