using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>A membership table keyed by subject and tenant. A removed entry is an inactive member (fail closed).</summary>
public sealed class FakeAiMembership : IAiMembership
{
    private readonly Dictionary<(string Subject, Guid Tenant), AiMemberRights> _members = [];

    public FakeAiMembership Grant(string subject, Guid tenantId, AiMemberRights rights)
    {
        _members[(subject, tenantId)] = rights;
        return this;
    }

    public FakeAiMembership Remove(string subject, Guid tenantId)
    {
        _members.Remove((subject, tenantId));
        return this;
    }

    public Task<AiMemberRights?> FindActiveMemberRightsAsync(string identitySubject, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<AiMemberRights?>(_members.TryGetValue((identitySubject, tenantId), out var rights) ? rights : null);
}
