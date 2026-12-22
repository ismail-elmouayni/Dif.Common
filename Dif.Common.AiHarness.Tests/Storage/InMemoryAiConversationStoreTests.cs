using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Testing.Contracts;

namespace Dif.Common.AiHarness.Tests.Storage;

/// <summary>Runs the conversation store contract against the in-memory store.</summary>
public sealed class InMemoryAiConversationStoreTests : AiConversationStoreContract
{
    private readonly InMemoryStoreFixture _fixture = new();

    protected override (IAiConversationStore Store, Action<AiConversation> Add) CreateStore() => _fixture.Conversations();
}
