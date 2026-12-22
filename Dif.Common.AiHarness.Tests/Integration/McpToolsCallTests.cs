using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>An MCP client calls a tool with its token: the same capability, through the same executor, as the chat, within the limits.</summary>
public sealed class McpToolsCallTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task ToolsCall_WhenConnectionGranted_ShouldRunTheSameCapabilityAsTheChat_AC2_3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var token = scenario.McpToken(connectionId);

        var answer = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });
        var text = answer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? string.Empty;

        Assert.Multiple(
            () => Assert.Null(answer["error"]),
            () => Assert.Contains(DummyCapabilities.ListedLabel, text, StringComparison.Ordinal),
            () => Assert.Contains(scenario.TenantId.ToString(), text, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ToolsCall_WhenResultExceedsTheLimit_ShouldRefuseWithResultTooLarge_AC4_7()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();

        var answer = await scenario.CallMcpToolAsync(scenario.McpToken(connectionId), DummyCapabilities.ExportItemsName, new { });
        var text = answer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? answer.ToJsonString();

        Assert.Multiple(
            () => Assert.Contains(McpRefusalCodes.ResultTooLarge, text, StringComparison.Ordinal),
            () => Assert.DoesNotContain(new string('x', 1000), text, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ToolsCall_WhenInformationToolAsked_ShouldListTheCapabilitiesTheClientCannotUse_AC4_3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        fixture.Membership.Grant(scenario.Subject, scenario.TenantId, new AiMemberRights(CanRead: true, CanWrite: false, IsImpersonating: false));

        var answer = await scenario.CallMcpToolAsync(scenario.McpToken(connectionId), DummyCapabilities.ListUnavailableName, new { });
        var text = answer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? answer.ToJsonString();

        Assert.Multiple(
            () => Assert.Null(answer["error"]),
            () => Assert.Contains(DummyCapabilities.RenameItemName, text, StringComparison.Ordinal),
            () => Assert.Contains(McpRefusalCodes.MemberRightMissing, text, StringComparison.Ordinal));
    }
}
