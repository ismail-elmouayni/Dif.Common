using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>
/// The contract of <see cref="IAiConnectionStore"/>, shared by every implementation. A subclass provides a store and the seeding of a row (the in-memory
/// store, and later the EF store of the host). Connections are per user: one user never sees another user's key.
/// </summary>
public abstract class AiConnectionStoreContract
{
    /// <summary>Returns an empty store and the function that stores a connection in it.</summary>
    protected abstract (IAiConnectionStore Store, Action<AiProviderConnection> Add) CreateStore();

    [Fact]
    public async Task Find_WhenStoredForAnotherUser_ShouldNotReturnTheConnection_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        add(StoreContractData.Connection(owner, AiProviderId.Anthropic));

        var ownerFound = await store.FindAsync(owner, AiProviderId.Anthropic, CancellationToken.None);
        var otherFound = await store.FindAsync(other, AiProviderId.Anthropic, CancellationToken.None);

        Assert.Multiple(
            () => Assert.NotNull(ownerFound),
            () => Assert.Null(otherFound));
    }

    [Fact]
    public async Task List_WhenUserHasAConnectionAndAnotherUserToo_ShouldReturnOnlyTheCallersConnections_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        add(StoreContractData.Connection(owner, AiProviderId.Anthropic));
        add(StoreContractData.Connection(Guid.NewGuid(), AiProviderId.OpenAI));

        var listed = await store.ListAsync(owner, CancellationToken.None);

        Assert.Multiple(
            () => Assert.Single(listed),
            () => Assert.Equal(AiProviderId.Anthropic, listed[0].Provider));
    }

    [Fact]
    public async Task Remove_WhenStored_ShouldNoLongerFindTheConnection_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var connection = StoreContractData.Connection(owner, AiProviderId.Anthropic);
        add(connection);

        store.Remove(connection);
        var found = await store.FindAsync(owner, AiProviderId.Anthropic, CancellationToken.None);

        Assert.Null(found);
    }
}
