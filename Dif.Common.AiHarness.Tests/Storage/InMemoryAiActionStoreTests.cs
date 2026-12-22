using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Testing.Contracts;

namespace Dif.Common.AiHarness.Tests.Storage;

/// <summary>Runs the action store contract against the in-memory store.</summary>
public sealed class InMemoryAiActionStoreTests : AiActionStoreContract
{
    private readonly InMemoryStoreFixture _fixture = new();

    protected override (IAiActionStore Store, Action<AiActionRecord> Add) CreateStore() => _fixture.Actions();
}
