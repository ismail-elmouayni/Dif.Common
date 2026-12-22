namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// Audit trail of the harness. Hosts forward the records to their own audit writer. A record never contains a key, a credential or a full tool
/// result: <paramref name="detailsJson"/> is a summary chosen by the harness.
/// </summary>
public interface IAiAuditStore
{
    void Record(Guid tenantId, string action, string entityType, string entityId, string detailsJson);
}
