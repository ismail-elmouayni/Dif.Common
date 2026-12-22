using Bunit;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.AiMcpConnections;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class McpConnectionsListTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task McpConnectionsList_WhenOwnConnectionLoaded_ShouldListItWithARevokeButton_AC7_1()
    {
        var connection = new McpConnectionResponse(
            AiTestData.ConnectionId, "Claude", AiTestData.Tenant, "Tenant", AiTestData.Now, null, AiTestData.Now.AddDays(90),
            ["mcp:read"], "Active", null);
        var scenario = new AiMcpConnectionsFixture().CreateList().WithOwnConnections(1, connection);
        await scenario.ActAsync(vm => vm.LoadAsync());

        var list = _fixture.RenderComponent<McpConnectionsList>(parameters => parameters.Add(p => p.Vm, scenario.List));

        Assert.Multiple(
            () => Assert.NotEmpty(list.FindAll("[data-testid='aih-mcp-table']")),
            () => Assert.NotEmpty(list.FindAll("[data-testid='aih-mcp-revoke']")));
    }

    [Fact]
    public void McpConnectionsList_WhenNothingIsLoaded_ShouldShowTheEmptyState_AC7_1()
    {
        var scenario = new AiMcpConnectionsFixture().CreateList();

        var list = _fixture.RenderComponent<McpConnectionsList>(parameters => parameters.Add(p => p.Vm, scenario.List));

        Assert.NotEmpty(list.FindAll("[data-testid='aih-mcp-empty']"));
    }
}
