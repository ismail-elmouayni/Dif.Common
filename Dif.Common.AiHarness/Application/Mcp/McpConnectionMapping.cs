using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>Maps the external connections to their Contracts. The state is computed from the connection and the tenant policy at the time of the query. Never a token.</summary>
public static class McpConnectionMapping
{
    public static McpConnectionResponse ToResponse(AiMcpConnection connection, string tenantName, TenantAiPolicy policy, DateTimeOffset now) =>
        new(
            connection.Id,
            connection.DeclaredClientName,
            connection.TenantId,
            tenantName,
            connection.CreatedAt,
            connection.LastUsedAt,
            connection.ExpiresAt,
            connection.GrantedScopes,
            StateOf(connection, policy, now),
            connection.RevokedAt);

    /// <summary>Revoked, then expired, then the tenant gates in the order the executor applies them.</summary>
    public static string StateOf(AiMcpConnection connection, TenantAiPolicy policy, DateTimeOffset now)
    {
        if (connection.RevokedAt is not null)
        {
            return AiNames.McpConnectionStates.Revoked;
        }

        if (now >= connection.ExpiresAt)
        {
            return AiNames.McpConnectionStates.Expired;
        }

        if (!policy.Enabled)
        {
            return AiNames.McpConnectionStates.AssistantDisabled;
        }

        if (policy.SuspendedAt is not null)
        {
            return AiNames.McpConnectionStates.AssistantSuspended;
        }

        return policy.AllowExternalMcpClients
            ? AiNames.McpConnectionStates.Connected
            : AiNames.McpConnectionStates.McpNotAllowed;
    }
}
