using Dif.Common.AiHarness.Application.Ports.Storage;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>
/// The contract of <see cref="IAiAuditStore"/>. The port only writes, so the subclass also provides the read-back of the actions recorded for a tenant
/// (in memory, or with a query on the host's audit table).
/// </summary>
public abstract class AiAuditStoreContract
{
    protected abstract (IAiAuditStore Store, Func<Guid, IReadOnlyList<string>> ActionsOf) CreateStore();

    [Fact]
    public void Record_WhenCalled_ShouldKeepTheEntryForItsTenantOnly_AC6_1()
    {
        var (store, actionsOf) = CreateStore();
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();

        store.Record(tenant, "ai.action_proposed", "AiActionRecord", Guid.NewGuid().ToString("D"), "{\"capability\":\"rename_item\"}");

        Assert.Multiple(
            () => Assert.Equal(["ai.action_proposed"], actionsOf(tenant)),
            () => Assert.Empty(actionsOf(other)));
    }
}
