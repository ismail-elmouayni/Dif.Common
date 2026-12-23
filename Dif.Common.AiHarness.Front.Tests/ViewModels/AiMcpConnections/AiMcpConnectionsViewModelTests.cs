using System.Globalization;
using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiMcpConnections;

/// <summary>The MCP connections list: the caller's revocable connections, the read-only tenant list, the confirmation and the paging.</summary>
public sealed class AiMcpConnectionsViewModelTests
{
    private readonly AiMcpConnectionsFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenOwnConnections_ShouldListThemAndAllowRevocationOfActiveOnes()
    {
        var active = AiTestData.McpConnection("Claude Desktop");
        var revoked = AiTestData.McpConnection("Ancien client", "Revoked");
        var scenario = _fixture.CreateList().WithOwnConnections(2, active, revoked);

        await scenario.ActAsync(list => list.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal(2, scenario.List.Items.Count),
            () => Assert.False(scenario.List.IsTenantMode),
            () => Assert.True(scenario.List.CanRevoke(active)),
            () => Assert.False(scenario.List.CanRevoke(revoked)),
            () => Assert.Equal("mcp.state.connected", scenario.List.StateText(active)));
    }

    [Fact]
    public async Task LoadAsync_WhenTenantMode_ShouldBeReadOnly()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList().WithTenantConnections(connection);

        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.True(scenario.List.IsTenantMode),
            () => Assert.False(scenario.List.CanRevoke(connection)),
            () => Assert.Single(scenario.List.Items));
    }

    [Fact]
    public async Task LoadAsync_WhenUnreachable_ShouldReportUnavailable()
    {
        var scenario = _fixture.CreateList().WithOwnConnectionsUnavailable();

        await scenario.ActAsync(list => list.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.List.Error),
            () => Assert.Empty(scenario.List.Items),
            () => Assert.False(scenario.List.Loading));
    }

    [Fact]
    public async Task ConfirmRevokeAsync_WhenConfirmed_ShouldRevokeAndReadTheListAgain()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList()
            .WithOwnConnections(1, connection)
            .WithRevokeAnswer(connection.Id, HttpStatusCode.NoContent);
        await scenario.ActAsync(list => list.LoadAsync());
        scenario.Act(list => list.AskRevoke(connection));

        await scenario.ActAsync(list => list.ConfirmRevokeAsync());

        Assert.Multiple(
            () => Assert.Equal("mcp.revoke.status|Claude Desktop", scenario.List.Status),
            () => Assert.Null(scenario.List.PendingRevoke),
            () => Assert.Equal(connection.Id, scenario.List.TakeFocusRow()),
            () => Assert.Single(scenario.Requests, request => request.Method == "DELETE"),
            () => Assert.Equal(2, scenario.Requests.Count(request => request.Path == "/ai/mcp/connections")));
    }

    [Fact]
    public void CancelRevoke_WhenAskedFirst_ShouldNotCallTheServer()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList().WithOwnConnections(1, connection);
        scenario.Act(list => list.AskRevoke(connection));

        scenario.Act(list => list.CancelRevoke());

        Assert.Multiple(
            () => Assert.Null(scenario.List.PendingRevoke),
            () => Assert.Empty(scenario.Requests));
    }

    [Fact]
    public async Task ConfirmRevokeAsync_WhenNoAnswer_ShouldReportUnavailableAndKeepTheList()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList()
            .WithOwnConnections(1, connection)
            .WithRevokeNoAnswer(connection.Id);
        await scenario.ActAsync(list => list.LoadAsync());
        scenario.Act(list => list.AskRevoke(connection));

        await scenario.ActAsync(list => list.ConfirmRevokeAsync());

        Assert.Multiple(
            () => Assert.Equal("mcp.revoke.unavailable", scenario.List.Error),
            () => Assert.Null(scenario.List.PendingRevoke),
            () => Assert.Single(scenario.List.Items));
    }

    [Fact]
    public async Task ConfirmRevokeAsync_WhenRefused_ShouldReportTheRevokeError()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList()
            .WithOwnConnections(1, connection)
            .WithRevokeAnswer(connection.Id, HttpStatusCode.Conflict);
        await scenario.ActAsync(list => list.LoadAsync());
        scenario.Act(list => list.AskRevoke(connection));

        await scenario.ActAsync(list => list.ConfirmRevokeAsync());

        Assert.Equal("mcp.revoke.error", scenario.List.Error);
    }

    [Fact]
    public async Task ChangePageAsync_WhenMoreThanOnePage_ShouldRequestTheNextPage()
    {
        var scenario = _fixture.CreateList().WithOwnConnections(45);
        await scenario.ActAsync(list => list.LoadAsync());

        await scenario.ActAsync(list => list.ChangePageAsync(2));

        Assert.Multiple(
            () => Assert.Equal(3, scenario.List.PageCount),
            () => Assert.Equal(2, scenario.List.PageNumber),
            () => Assert.True(scenario.List.HasPrevious),
            () => Assert.True(scenario.List.HasNext),
            () => Assert.Contains("page=2", scenario.Requests[^1].Query));
    }

    [Fact]
    public void ScopeText_WhenScopesDiffer_ShouldSayReadOnlyOrReadAndWrite_AC10_1()
    {
        var list = _fixture.CreateList().List;

        Assert.Multiple(
            () => Assert.Equal("mcp.access.read", list.ScopeText(AiTestData.McpConnection("Claude", "Connected", "mcp:read"))),
            () => Assert.Equal("mcp.access.readWrite", list.ScopeText(AiTestData.McpConnection("Claude", "Connected", "mcp:read", "mcp:write"))));
    }

    [Fact]
    public void LastUsedText_WhenTodayYesterdayOlderOrNever_ShouldSayItInWords_AC10_1()
    {
        var list = _fixture.CreateList().List;
        var older = AiTestData.Now.AddDays(-2);

        Assert.Multiple(
            () => Assert.Equal("mcp.lastUsed|common.today|08:30", list.LastUsedText(AiTestData.McpConnectionUsedAt(AiTestData.Now.AddMinutes(-30)))),
            () => Assert.Equal("mcp.lastUsed|common.yesterday|09:00", list.LastUsedText(AiTestData.McpConnectionUsedAt(AiTestData.Now.AddDays(-1)))),
            () => Assert.Equal($"mcp.lastUsed|common.onDate|{older.ToString("d", CultureInfo.CurrentUICulture)}", list.LastUsedText(AiTestData.McpConnectionUsedAt(older))),
            () => Assert.Equal("mcp.neverUsed", list.LastUsedText(AiTestData.McpConnectionUsedAt(null))));
    }

    [Fact]
    public async Task StateText_WhenStateIsUnknown_ShouldShowTheUnknownText()
    {
        var connection = AiTestData.McpConnection("Claude Desktop", "Unexpected");
        var scenario = _fixture.CreateList().WithOwnConnections(1, connection);
        await scenario.ActAsync(list => list.LoadAsync());

        Assert.Equal("mcp.state.unknown", scenario.List.StateText(connection));
    }

    [Fact]
    public void RevokeMessage_WhenCalled_ShouldNameTheClientAndKeepTheNoUndoWarning()
    {
        var connection = AiTestData.McpConnection("Claude Desktop");
        var scenario = _fixture.CreateList();

        var message = scenario.List.RevokeMessage(connection);

        Assert.Equal("mcp.revoke.message|Claude Desktop", message);
    }
}
