namespace Dif.Common.AiHarness.Application.Ports;

/// <summary>Fail-closed default of the membership port: no subject is an active member.</summary>
public sealed class UnavailableAiMembership : IAiMembership
{
    public Task<AiMemberRights?> FindActiveMemberRightsAsync(string identitySubject, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<AiMemberRights?>(null);
}

/// <summary>Fail-closed default of the tenant directory: no tenant is accessible and none has a name.</summary>
public sealed class UnavailableAiTenantDirectory : IAiTenantDirectory
{
    public Task<IReadOnlyList<AiTenantSummary>> ListAccessibleTenantsAsync(string identitySubject, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AiTenantSummary>>([]);

    public Task<string?> FindTenantNameAsync(Guid tenantId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}

/// <summary>Fail-closed default of the change scrubber: nothing is tracked, nothing to detach.</summary>
public sealed class NoOpAiChangeScrubber : Storage.IAiChangeScrubber
{
    public void DetachNonAiEntries()
    {
    }
}
