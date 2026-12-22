using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>In-memory <see cref="IAiMcpConnectionStore"/>.</summary>
public sealed class InMemoryAiMcpConnectionStore : IAiMcpConnectionStore
{
    private readonly List<AiMcpConnection> _connections = [];

    public IReadOnlyList<AiMcpConnection> Connections => _connections;

    public Task<AiMcpConnection?> FindAsync(Guid connectionId, CancellationToken cancellationToken) =>
        Task.FromResult(_connections.FirstOrDefault(item => item.Id == connectionId));

    public Task RecordUseAsync(AiMcpConnection connection, DateTimeOffset usedAt, CancellationToken cancellationToken)
    {
        connection.Touch(usedAt);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<AiMcpConnection> Items, int TotalCount)> ListByUserAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var owned = _connections.Where(item => item.UserId == userId).OrderByDescending(item => item.CreatedAt).ToList();
        return Task.FromResult<(IReadOnlyList<AiMcpConnection>, int)>((owned.Skip((page - 1) * pageSize).Take(pageSize).ToList(), owned.Count));
    }

    public Task<(IReadOnlyList<AiMcpConnection> Items, int TotalCount)> ListByTenantAsync(Guid tenantId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var owned = _connections.Where(item => item.TenantId == tenantId).OrderByDescending(item => item.CreatedAt).ToList();
        return Task.FromResult<(IReadOnlyList<AiMcpConnection>, int)>((owned.Skip((page - 1) * pageSize).Take(pageSize).ToList(), owned.Count));
    }

    public Task<IReadOnlyList<AiMcpConnection>> ListUnrevokedForClientAsync(Guid userId, Guid tenantId, string clientId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AiMcpConnection>>(_connections
            .Where(item => item.UserId == userId && item.TenantId == tenantId && item.ClientId == clientId && item.RevokedAt is null)
            .ToList());

    public void Add(AiMcpConnection connection) => _connections.Add(connection);

    public Task<int> PurgeAsync(DateTimeOffset endedBefore, DateTimeOffset unusedCreatedBefore, CancellationToken cancellationToken)
    {
        var removed = _connections.RemoveAll(item =>
            (item.RevokedAt is { } revoked && revoked < endedBefore)
            || (item.ExpiresAt < endedBefore)
            || (item.LastUsedAt is null && item.CreatedAt < unusedCreatedBefore));
        return Task.FromResult(removed);
    }
}
