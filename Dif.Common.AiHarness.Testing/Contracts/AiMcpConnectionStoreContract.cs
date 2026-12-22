using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Mcp;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>
/// The contract of <see cref="IAiMcpConnectionStore"/>: an MCP connection is read by id, listed per user or per tenant with a total, and the active
/// connections of a user, tenant and client are found for the consent of the same client.
/// </summary>
public abstract class AiMcpConnectionStoreContract
{
    protected abstract (IAiMcpConnectionStore Store, Action<AiMcpConnection> Add) CreateStore();

    [Fact]
    public async Task Find_WhenStored_ShouldReturnTheConnectionById_AC4_5()
    {
        var (store, add) = CreateStore();
        var connection = StoreContractData.McpConnection(Guid.NewGuid(), Guid.NewGuid(), "client-a");
        add(connection);

        var found = await store.FindAsync(connection.Id, CancellationToken.None);

        Assert.Equal(connection.Id, found?.Id);
    }

    [Fact]
    public async Task ListByUser_WhenPagedAndTwoUsersHaveConnections_ShouldReturnOnlyTheCallersTotal_AC4_5()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        add(StoreContractData.McpConnection(owner, Guid.NewGuid(), "client-a"));
        add(StoreContractData.McpConnection(owner, Guid.NewGuid(), "client-b"));
        add(StoreContractData.McpConnection(Guid.NewGuid(), Guid.NewGuid(), "client-c"));

        var (items, total) = await store.ListByUserAsync(owner, 1, 1, CancellationToken.None);

        Assert.Multiple(
            () => Assert.Equal(2, total),
            () => Assert.Single(items));
    }

    [Fact]
    public async Task ListUnrevokedForClient_WhenActiveForTheUserTenantAndClient_ShouldReturnIt_AC4_5()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        add(StoreContractData.McpConnection(owner, tenant, "client-a"));

        var matching = await store.ListUnrevokedForClientAsync(owner, tenant, "client-a", CancellationToken.None);
        var otherClient = await store.ListUnrevokedForClientAsync(owner, tenant, "client-z", CancellationToken.None);

        Assert.Multiple(
            () => Assert.Single(matching),
            () => Assert.Empty(otherClient));
    }
}
