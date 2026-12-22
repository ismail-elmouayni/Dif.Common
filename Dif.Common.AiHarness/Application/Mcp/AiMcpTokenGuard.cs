using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>
/// Decides whether a token-endpoint grant (code exchange or refresh) of an external connection is still allowed, and records its use. A member no
/// longer active in the tenant ends the connection with the reason <see cref="AiMcpRevocationReason.MemberRemoved"/>. The last use or the revocation
/// is saved in one atomic scope (the caller's scope when one is already active), so a grant never records a use that was not persisted.
/// </summary>
public sealed class AiMcpTokenGuard(IAiMcpConnectionStore connections, IAiMembership membership, IUnitOfWork unitOfWork, TimeProvider clock) : IAiMcpTokenGuard
{
    public async Task<bool> CheckGrantAsync(Guid connectionId, string identitySubject, CancellationToken cancellationToken)
    {
        var connection = await connections.FindAsync(connectionId, cancellationToken);
        var now = clock.GetUtcNow();
        if (connection is null || connection.RevokedAt is not null || !connection.IsActive(now))
        {
            return false;
        }

        await using var transaction = unitOfWork.IsActive ? null : await unitOfWork.BeginAsync(cancellationToken);
        if (await membership.FindActiveMemberRightsAsync(identitySubject, connection.TenantId, cancellationToken) is null)
        {
            connection.Revoke(AiMcpRevocationReason.MemberRemoved, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await CommitAsync(transaction, cancellationToken);
            return false;
        }

        await connections.RecordUseAsync(connection, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return true;
    }

    private static Task CommitAsync(IAtomicTransaction? transaction, CancellationToken cancellationToken) =>
        transaction is null ? Task.CompletedTask : transaction.CommitAsync(cancellationToken);
}
