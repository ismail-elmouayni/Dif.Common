using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// The actions requested by the assistant, which are also their audit rows. <see cref="FindAsync"/> is user-scoped (a user only decides or
/// rechecks their own actions); <see cref="ListAsync"/> is the tenant administrator's audit view.
/// </summary>
public interface IAiActionStore
{
    Task<AiActionRecord?> FindAsync(Guid actionId, Guid userId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// The unexpired action awaiting confirmation for the same user, tenant, capability and arguments hash. A replayed external call reuses it
    /// instead of creating a second pending write or transmission.
    /// </summary>
    Task<AiActionRecord?> FindPendingByHashAsync(
        Guid userId,
        Guid tenantId,
        string capability,
        string argsHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>One page of the tenant's actions; <paramref name="accessMode"/> keeps only the API-key or the external MCP ones when set.</summary>
    Task<(IReadOnlyList<AiActionRecord> Items, int TotalCount)> ListAsync(
        Guid tenantId,
        Guid? userId,
        AiActionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken,
        AiAccessMode? accessMode = null,
        bool withFindings = false);

    /// <summary>The pending actions of the user in the tenant: exact count, at most <paramref name="take"/> items by CreatedAt then Id.</summary>
    Task<(int Count, IReadOnlyList<AiActionRecord> Items)> ListPendingAsync(
        Guid tenantId,
        Guid userId,
        DateTimeOffset now,
        int take,
        CancellationToken cancellationToken);

    /// <summary>
    /// The reference ids among the given ones that have an action awaiting confirmation, not expired, of any user of the tenant. Lets the host
    /// flag the objects it shows that are waiting for a decision.
    /// </summary>
    Task<IReadOnlySet<Guid>> ListPendingTargetRefIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> targetRefIds,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    void Add(AiActionRecord action);
}
