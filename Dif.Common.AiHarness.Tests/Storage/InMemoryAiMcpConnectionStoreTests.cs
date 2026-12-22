using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Testing.Contracts;

namespace Dif.Common.AiHarness.Tests.Storage;

/// <summary>Runs the MCP connection store contract against the in-memory store.</summary>
public sealed class InMemoryAiMcpConnectionStoreTests : AiMcpConnectionStoreContract
{
    private readonly InMemoryStoreFixture _fixture = new();

    protected override (IAiMcpConnectionStore Store, Action<AiMcpConnection> Add) CreateStore() => _fixture.McpConnections();
}
