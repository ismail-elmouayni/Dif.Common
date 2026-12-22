using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Conversations;
using Xunit;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>The contract of <see cref="IAiConversationStore"/>: conversations are isolated per user and per tenant, and listing is paged with a total.</summary>
public abstract class AiConversationStoreContract
{
    protected abstract (IAiConversationStore Store, Action<AiConversation> Add) CreateStore();

    [Fact]
    public async Task Find_WhenAskedWithAnotherTenant_ShouldNotReturnTheConversation_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var conversation = StoreContractData.Conversation(owner, tenant);
        add(conversation);

        var sameTenant = await store.FindAsync(conversation.Id, owner, tenant, CancellationToken.None);
        var otherTenant = await store.FindAsync(conversation.Id, owner, Guid.NewGuid(), CancellationToken.None);

        Assert.Multiple(
            () => Assert.NotNull(sameTenant),
            () => Assert.Null(otherTenant));
    }

    [Fact]
    public async Task List_WhenPagedAndThreeExist_ShouldReturnThePageAndTheTotal_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        add(StoreContractData.Conversation(owner, tenant));
        add(StoreContractData.Conversation(owner, tenant));
        add(StoreContractData.Conversation(owner, tenant));

        var (items, total) = await store.ListAsync(owner, tenant, 1, 2, CancellationToken.None);

        Assert.Multiple(
            () => Assert.Equal(3, total),
            () => Assert.Equal(2, items.Count));
    }

    [Fact]
    public async Task Remove_WhenStored_ShouldNoLongerFindTheConversation_AC6_1()
    {
        var (store, add) = CreateStore();
        var owner = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var conversation = StoreContractData.Conversation(owner, tenant);
        add(conversation);

        store.Remove(conversation);
        var found = await store.FindAsync(conversation.Id, owner, tenant, CancellationToken.None);

        Assert.Null(found);
    }
}
