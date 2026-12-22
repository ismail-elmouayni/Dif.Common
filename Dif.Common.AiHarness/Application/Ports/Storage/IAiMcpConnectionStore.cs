using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// External MCP connections. The aggregate is not tenant-scoped: the member's list spans tenants, so every list takes the user or the tenant
/// explicitly and never reads another member's rows.
/// </summary>
public interface IAiMcpConnectionStore
{
    /// <summary>The connection by identifier, whatever its state; the caller checks ownership and activity.</summary>
    Task<AiMcpConnection?> FindAsync(Guid connectionId, CancellationToken cancellationToken);

    /// <summary>
    /// Records a use without overwriting a later use or a concurrent change to the connection's security state. Must be called within the same
    /// unit of work as the tool action and its audit.
    /// </summary>
    Task RecordUseAsync(AiMcpConnection connection, DateTimeOffset usedAt, CancellationToken cancellationToken);

    /// <summary>One page of the member's own connections, across tenants, newest first.</summary>
    Task<(IReadOnlyList<AiMcpConnection> Items, int TotalCount)> ListByUserAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>One page of the connections of a tenant, newest first (read-only view of its administrator).</summary>
    Task<(IReadOnlyList<AiMcpConnection> Items, int TotalCount)> ListByTenantAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>
    /// The member's connections for one client and one tenant that are not revoked yet, expired ones included: a new consent for the same triple
    /// replaces them (one connection per client and tenant).
    /// </summary>
    Task<IReadOnlyList<AiMcpConnection>> ListUnrevokedForClientAsync(
        Guid userId,
        Guid tenantId,
        string clientId,
        CancellationToken cancellationToken);

    void Add(AiMcpConnection connection);

    /// <summary>
    /// Deletes the connections that ended before the cutoffs: revoked or expired before <paramref name="endedBefore"/>, and never used and created
    /// before <paramref name="unusedCreatedBefore"/>. Returns the number deleted.
    /// </summary>
    Task<int> PurgeAsync(DateTimeOffset endedBefore, DateTimeOffset unusedCreatedBefore, CancellationToken cancellationToken);
}
