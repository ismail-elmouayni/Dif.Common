using Dif.Common.AiHarness.Application.Ports.Storage;

namespace Dif.Common.AiHarness.Testing.Stores;

/// <summary>One audit record kept by <see cref="InMemoryAiAuditStore"/>.</summary>
public sealed record InMemoryAiAuditRecord(Guid TenantId, string Action, string EntityType, string EntityId, string DetailsJson);

/// <summary>In-memory <see cref="IAiAuditStore"/> that keeps every record, so tests can search them (for example for a leaked key).</summary>
public sealed class InMemoryAiAuditStore : IAiAuditStore
{
    private readonly List<InMemoryAiAuditRecord> _records = [];

    public IReadOnlyList<InMemoryAiAuditRecord> Records => _records;

    public void Record(Guid tenantId, string action, string entityType, string entityId, string detailsJson) =>
        _records.Add(new InMemoryAiAuditRecord(tenantId, action, entityType, entityId, detailsJson));
}
