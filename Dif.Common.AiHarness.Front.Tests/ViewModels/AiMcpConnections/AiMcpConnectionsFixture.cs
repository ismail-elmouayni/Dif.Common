using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiMcpConnections;

/// <summary>Owns the MCP list construction: the caller's own connections or the tenant's, and the scripted revocation answers.</summary>
public sealed class AiMcpConnectionsFixture
{
    public AiMcpConnectionsScenario CreateList() => new();
}

/// <summary>The fluent scenario of the MCP list: <c>With…</c> scripts the answers, <c>ActAsync</c> runs one action on the list.</summary>
public sealed class AiMcpConnectionsScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private AiMcpConnectionsViewModel? _list;

    public AiMcpConnectionsViewModel List => _list ??= new AiMcpConnectionsViewModel(
        new AiHarnessClient(_http.Http, new AiHarnessClientOptions()),
        _texts,
        new AiViewModelOptions { Clock = new FixedClock(AiTestData.Now) });

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    public AiMcpConnectionsScenario WithOwnConnections(int totalCount, params McpConnectionResponse[] connections) =>
        Script(() => _http.Answer("GET", "/ai/mcp/connections", HttpStatusCode.OK, AiTestData.Paged(totalCount, connections)));

    public AiMcpConnectionsScenario WithOwnConnectionsUnavailable() =>
        Script(() => _http.NoAnswer("GET", "/ai/mcp/connections"));

    public AiMcpConnectionsScenario WithTenantConnections(params McpConnectionResponse[] connections) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath("/mcp/connections"), HttpStatusCode.OK, AiTestData.Paged(connections.Length, connections)));

    public AiMcpConnectionsScenario WithRevokeAnswer(Guid connectionId, HttpStatusCode status, object? body = null) =>
        Script(() => _http.Answer("DELETE", $"/ai/mcp/connections/{connectionId:D}", status, body));

    public AiMcpConnectionsScenario WithRevokeNoAnswer(Guid connectionId) =>
        Script(() => _http.NoAnswer("DELETE", $"/ai/mcp/connections/{connectionId:D}"));

    public async Task<AiMcpConnectionsScenario> ActAsync(Func<AiMcpConnectionsViewModel, Task> action)
    {
        await action(List);
        return this;
    }

    public AiMcpConnectionsScenario Act(Action<AiMcpConnectionsViewModel> action)
    {
        action(List);
        return this;
    }

    private AiMcpConnectionsScenario Script(Action script)
    {
        script();
        return this;
    }
}
