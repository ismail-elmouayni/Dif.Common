using System.Net;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>AC-4.7: the MCP endpoint speaks Streamable HTTP (a JSON-RPC answer as JSON or as one event-stream message), and refuses a body beyond the argument limit.</summary>
public sealed class McpStreamableHttpTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task ToolsList_WhenClientAcceptsJsonAndEventStream_ShouldAnswerTheJsonRpcResultOverStreamableHttp_AC4_7()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();

        var response = await scenario.PostMcpAsync(scenario.McpToken(connectionId), "tools/list", new { });
        var answer = await HttpResponses.JsonAsync(response);
        var mediaType = response.Content.Headers.ContentType?.MediaType;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Contains(mediaType, new[] { "application/json", "text/event-stream" }),
            () => Assert.Null(answer["error"]),
            () => Assert.NotNull(answer["result"]?["tools"]));
    }

    [Fact]
    public async Task ToolsCall_WhenBodyExceedsTheArgumentLimitPlusEnvelope_ShouldAnswer413BeforeParsing_AC4_7()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();

        var response = await scenario.PostMcpAsync(
            scenario.McpToken(connectionId),
            "tools/call",
            new { name = DummyCapabilities.ListItemsName, arguments = new { label = new string('x', 60_000) } });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }
}
