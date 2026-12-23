using Bunit;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.AiMcpConnections;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The list of the external connections: one line each, the confirmed revocation, the read-only tenant list and the empty state.</summary>
public sealed class McpConnectionsListTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();
    private readonly AiMcpConnectionsScenario _scenario = new AiMcpConnectionsFixture().CreateList();

    public void Dispose() => _fixture.Dispose();

    private async Task<IRenderedComponent<McpConnectionsList>> RenderAsync(Func<AiMcpConnectionsViewModel, Task> load)
    {
        await _scenario.ActAsync(load);
        return _fixture.RenderComponent<McpConnectionsList>(parameters => parameters.Add(p => p.Vm, _scenario.List));
    }

    [Fact]
    public async Task McpConnectionsList_WhenOwnConnectionsLoaded_ShouldShowOneLineEachWithRevokeOnTheActiveOnes_AC10_1_AC10_2()
    {
        _scenario.WithOwnConnections(45, AiTestData.McpConnection("Claude"), AiTestData.McpConnection("<b>Outil</b>", "Revoked"));

        var list = await RenderAsync(vm => vm.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal(new[] { "Claude", "<b>Outil</b>" }, list.FindAll("[data-testid='aih-mcp-row'] h3").Select(name => name.TextContent)),
            () => Assert.Equal("mcp.connection.summary|Organisation|mcp.access.read|mcp.neverUsed", list.Find(".aih-line-main p").TextContent),
            () => Assert.Single(list.FindAll("[data-testid='aih-mcp-revoke']")),
            () => Assert.NotEmpty(list.FindAll(".aih-pagination")));
    }

    [Fact]
    public async Task McpConnectionsList_WhenRevokeAsked_ShouldConfirmBeforeAnyCall_AC10_3()
    {
        _scenario.WithOwnConnections(1, AiTestData.McpConnection("Claude"));
        var list = await RenderAsync(vm => vm.LoadAsync());

        list.Find("[data-testid='aih-mcp-revoke']").Click();

        Assert.Multiple(
            () => Assert.Contains("mcp.revoke.message|Claude", list.Find("[role='dialog']").TextContent),
            () => Assert.DoesNotContain(_scenario.Requests, request => request.Method == "DELETE"));
    }

    [Fact]
    public async Task McpConnectionsList_WhenTenantMode_ShouldBeReadOnlyWithoutTheOrganisation()
    {
        _scenario.WithTenantConnections(AiTestData.McpConnection("Claude"));

        var list = await RenderAsync(vm => vm.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.StartsWith("mcp.connection.summary.tenant|", list.Find(".aih-line-main p").TextContent),
            () => Assert.Empty(list.FindAll("[data-testid='aih-mcp-revoke']")));
    }

    [Fact]
    public async Task McpConnectionsList_WhenThereIsNone_ShouldShowTheEmptyState_AC11_2()
    {
        _scenario.WithOwnConnections(0);

        var list = await RenderAsync(vm => vm.LoadAsync());

        Assert.NotEmpty(list.FindAll("[data-testid='aih-mcp-empty']"));
    }
}
