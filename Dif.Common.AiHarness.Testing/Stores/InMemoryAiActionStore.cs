using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>In-memory <see cref="IAiActionStore"/>.</summary>
public sealed class InMemoryAiActionStore : IAiActionStore
{
    private readonly List<AiActionRecord> _actions = [];

    public IReadOnlyList<AiActionRecord> Actions => _actions;

    public Task<AiActionRecord?> FindAsync(Guid actionId, Guid userId, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_actions.FirstOrDefault(item => item.Id == actionId && item.UserId == userId && item.TenantId == tenantId));

    public Task<AiActionRecord?> FindPendingByHashAsync(Guid userId, Guid tenantId, string capability, string argsHash, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(_actions.FirstOrDefault(item =>
            item.UserId == userId
            && item.TenantId == tenantId
            && item.Capability == capability
            && item.ArgsHash == argsHash
            && item.Status == AiActionStatus.AwaitingConfirmation
            && !item.IsExpired(now)));

    public Task<(IReadOnlyList<AiActionRecord> Items, int TotalCount)> ListAsync(
        Guid tenantId,
        Guid? userId,
        AiActionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken,
        AiAccessMode? accessMode = null,
        bool withFindings = false)
    {
        var matching = _actions
            .Where(item => item.TenantId == tenantId)
            .Where(item => userId is null || item.UserId == userId)
            .Where(item => status is null || item.Status == status)
            .Where(item => accessMode is null || item.AccessMode == accessMode)
            .OrderByDescending(item => item.CreatedAt)
            .ToList();
        var items = matching.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult<(IReadOnlyList<AiActionRecord>, int)>((items, matching.Count));
    }

    public Task<(int Count, IReadOnlyList<AiActionRecord> Items)> ListPendingAsync(Guid tenantId, Guid userId, DateTimeOffset now, int take, CancellationToken cancellationToken)
    {
        var pending = _actions
            .Where(item => item.TenantId == tenantId && item.UserId == userId)
            .Where(item => item.Status == AiActionStatus.AwaitingConfirmation && !item.IsExpired(now))
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToList();
        return Task.FromResult<(int, IReadOnlyList<AiActionRecord>)>((pending.Count, pending.Take(take).ToList()));
    }

    public Task<IReadOnlySet<Guid>> ListPendingTargetRefIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> targetRefIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> found = _actions
            .Where(item => item.TenantId == tenantId && item.Status == AiActionStatus.AwaitingConfirmation && !item.IsExpired(now))
            .Where(item => item.TargetRefId is { } target && targetRefIds.Contains(target))
            .Select(item => item.TargetRefId!.Value)
            .ToHashSet();
        return Task.FromResult(found);
    }

    public void Add(AiActionRecord action) => _actions.Add(action);
}
