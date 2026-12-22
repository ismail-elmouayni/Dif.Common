using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Testing.Stores;

namespace Dif.Common.AiHarness.Tests.Storage;

/// <summary>Creates the in-memory stores of the storage contract tests, each with the function that seeds it.</summary>
public sealed class InMemoryStoreFixture
{
    public (IAiConnectionStore Store, Action<AiProviderConnection> Add) Connections()
    {
        var store = new InMemoryAiConnectionStore();
        return (store, store.Add);
    }

    public (IAiConversationStore Store, Action<AiConversation> Add) Conversations()
    {
        var store = new InMemoryAiConversationStore();
        return (store, store.Add);
    }

    public (IAiActionStore Store, Action<AiActionRecord> Add) Actions()
    {
        var store = new InMemoryAiActionStore();
        return (store, store.Add);
    }

    public (IAiPolicyStore Store, Action<TenantAiPolicy> Add) Policies()
    {
        var store = new InMemoryAiPolicyStore();
        return (store, store.Add);
    }

    public (IAiMcpConnectionStore Store, Action<AiMcpConnection> Add) McpConnections()
    {
        var store = new InMemoryAiMcpConnectionStore();
        return (store, store.Add);
    }

    public (IAiAuditStore Store, Func<Guid, IReadOnlyList<string>> ActionsOf) Audit()
    {
        var store = new InMemoryAiAuditStore();
        return (store, tenant => store.Records.Where(record => record.TenantId == tenant).Select(record => record.Action).ToList());
    }
}
