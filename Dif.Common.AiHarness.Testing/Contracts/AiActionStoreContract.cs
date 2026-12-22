using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>The contract of <see cref="IAiActionStore"/>: an action is found by its owner and tenant only, and the pending list counts the caller's proposals.</summary>
public abstract class AiActionStoreContract
{
    protected abstract (IAiActionStore Store, Action<AiActionRecord> Add) CreateStore();

    [Fact]
    public async Task Find_WhenAskedByAnotherUser_ShouldNotReturnTheAction_AC5_3()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var action = StoreContractData.Action(owner, tenant, Guid.NewGuid());
        add(action);

        var ownerFound = await store.FindAsync(action.Id, owner, tenant, CancellationToken.None);
        var otherFound = await store.FindAsync(action.Id, Guid.NewGuid(), tenant, CancellationToken.None);

        Assert.Multiple(
            () => Assert.NotNull(ownerFound),
            () => Assert.Null(otherFound));
    }

    [Fact]
    public async Task ListPending_WhenOneProposalExists_ShouldCountItForTheCallerAndTenant_AC5_3()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        add(StoreContractData.Action(owner, tenant, Guid.NewGuid()));

        var (count, items) = await store.ListPendingAsync(tenant, owner, StoreContractData.Now, 10, CancellationToken.None);
        var (otherCount, _) = await store.ListPendingAsync(Guid.NewGuid(), owner, StoreContractData.Now, 10, CancellationToken.None);

        Assert.Multiple(
            () => Assert.Equal(1, count),
            () => Assert.Single(items),
            () => Assert.Equal(0, otherCount));
    }
}
