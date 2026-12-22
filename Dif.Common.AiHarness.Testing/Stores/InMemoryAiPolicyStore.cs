using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>In-memory <see cref="IAiPolicyStore"/>.</summary>
public sealed class InMemoryAiPolicyStore : IAiPolicyStore
{
    private readonly List<TenantAiPolicy> _policies = [];

    public Task<TenantAiPolicy?> FindAsync(Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_policies.FirstOrDefault(item => item.TenantId == tenantId));

    public Task<IReadOnlyList<TenantAiPolicy>> FindManyUnfilteredAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantAiPolicy>>(_policies.Where(item => tenantIds.Contains(item.TenantId)).ToList());

    public void Add(TenantAiPolicy policy) => _policies.Add(policy);
}
