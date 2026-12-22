using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// Decides whether a token-endpoint grant (code exchange or refresh) of an external connection is still allowed, and records its use. A member no
/// longer active in the tenant ends the connection with the reason <see cref="AiMcpRevocationReason.MemberRemoved"/>. The host saves the change.
/// </summary>
public sealed class AiMcpTokenGuard(IAiMcpConnectionStore connections, IAiMembership membership, TimeProvider clock) : IAiMcpTokenGuard
{
    public async Task<bool> CheckGrantAsync(Guid connectionId, string identitySubject, CancellationToken cancellationToken)
    {
        var connection = await connections.FindAsync(connectionId, cancellationToken);
        var now = clock.GetUtcNow();
        if (connection is null || connection.RevokedAt is not null || !connection.IsActive(now))
        {
            return false;
        }

        if (await membership.FindActiveMemberRightsAsync(identitySubject, connection.TenantId, cancellationToken) is null)
        {
            connection.Revoke(AiMcpRevocationReason.MemberRemoved, now);
            return false;
        }

        await connections.RecordUseAsync(connection, now, cancellationToken);
        return true;
    }
}
