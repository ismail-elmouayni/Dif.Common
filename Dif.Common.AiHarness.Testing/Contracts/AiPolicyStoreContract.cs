using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Policy;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>The contract of <see cref="IAiPolicyStore"/>: one policy per tenant, and the batch read returns exactly the requested tenants.</summary>
public abstract class AiPolicyStoreContract
{
    protected abstract (IAiPolicyStore Store, Action<TenantAiPolicy> Add) CreateStore();

    [Fact]
    public async Task Find_WhenStoredForOneTenant_ShouldNotReturnItForAnotherTenant_AC5_4()
    {
        var (store, add) = CreateStore();
        var tenant = Guid.NewGuid();
        add(StoreContractData.Policy(tenant));

        var found = await store.FindAsync(tenant, CancellationToken.None);
        var other = await store.FindAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Multiple(
            () => Assert.NotNull(found),
            () => Assert.Null(other));
    }

    [Fact]
    public async Task FindMany_WhenThreeTenantsAreStored_ShouldReturnOnlyTheRequestedOnes_AC5_4()
    {
        var (store, add) = CreateStore();
        var requested = Guid.NewGuid();
        var second = Guid.NewGuid();
        add(StoreContractData.Policy(requested));
        add(StoreContractData.Policy(second));
        add(StoreContractData.Policy(Guid.NewGuid()));

        var found = await store.FindManyUnfilteredAsync([requested, Guid.NewGuid()], CancellationToken.None);

        Assert.Multiple(
            () => Assert.Single(found),
            () => Assert.Equal(requested, found[0].TenantId));
    }
}
