using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.RevokeMcpConnection;

/// <summary>
/// Ends the connection with the reason User and revokes its authorization with every token. Idempotent: a second call changes nothing and writes no
/// second audit row.
/// </summary>
public sealed class RevokeMcpConnectionCommandHandler(
    IAiHostContext host,
    IAiMcpConnectionStore connections,
    IAiMcpAuthorizationServer server,
    IAiAuditStore audit,
    TimeProvider clock) : ICommandHandler<RevokeMcpConnectionCommand>
{
    public async Task<Result> HandleAsync(RevokeMcpConnectionCommand command, CancellationToken cancellationToken)
    {
        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var connection = await connections.FindAsync(command.ConnectionId, cancellationToken);
        if (connection is null || connection.UserId != userId)
        {
            return Result.Fail(new NotFoundError("The connection was not found.", "AiMcpConnection", command.ConnectionId.ToString()));
        }

        var wasActive = connection.RevokedAt is null;
        connection.Revoke(AiMcpRevocationReason.User, clock.GetUtcNow());
        await server.RevokeAuthorizationAsync(connection.AuthorizationId, cancellationToken);
        if (wasActive)
        {
            audit.Record(connection.TenantId, "ai.mcp_revoke", "AiMcpConnection", connection.Id.ToString(), "{\"reason\":\"user\"}");
        }

        return Result.Ok();
    }
}
