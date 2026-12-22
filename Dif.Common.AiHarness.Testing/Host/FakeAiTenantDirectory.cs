using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Testing.Host;

/// <summary>A tenant directory: which tenants a subject can reach and their names.</summary>
public sealed class FakeAiTenantDirectory : IAiTenantDirectory
{
    private readonly Dictionary<string, List<AiTenantSummary>> _bySubject = [];
    private readonly Dictionary<Guid, string> _names = [];

    public FakeAiTenantDirectory Add(string subject, Guid tenantId, string name, bool canAdministrate)
    {
        if (!_bySubject.TryGetValue(subject, out var list))
        {
            list = [];
            _bySubject[subject] = list;
        }

        list.Add(new AiTenantSummary(tenantId, name, canAdministrate));
        _names[tenantId] = name;
        return this;
    }

    public Task<IReadOnlyList<AiTenantSummary>> ListAccessibleTenantsAsync(string identitySubject, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AiTenantSummary>>(_bySubject.TryGetValue(identitySubject, out var list) ? list.ToList() : []);

    public Task<string?> FindTenantNameAsync(Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_names.TryGetValue(tenantId, out var name) ? name : null);
}
