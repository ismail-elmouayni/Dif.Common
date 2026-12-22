using Dif.Common.AiHarness.Domain.Policy;

namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>The AI policy of one tenant. Reads go through the host's tenant query filter.</summary>
public interface IAiPolicyStore
{
    Task<TenantAiPolicy?> FindAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// The policies of the given tenants, read without the ambient tenant filter. Used only to state the connections of a member, whose tenants are
    /// not the established one. The caller passes only the tenants it is entitled to read.
    /// </summary>
    Task<IReadOnlyList<TenantAiPolicy>> FindManyUnfilteredAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken);

    void Add(TenantAiPolicy policy);
}
