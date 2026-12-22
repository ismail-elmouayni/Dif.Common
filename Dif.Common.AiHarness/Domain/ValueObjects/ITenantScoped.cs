namespace Dif.Common.AiHarness.Domain.ValueObjects;

/// <summary>
/// Marker of a record that belongs to one tenant. Hosts apply their tenant query filter on every type implementing it.
/// </summary>
public interface ITenantScoped
{
    Guid TenantId { get; }
}
