using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>The two modes are independent and usable at the same time: a chat turn with the saved key and an MCP call with the grant both run.</summary>
public sealed class ApiKeyAndMcpTogetherTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task ChatAndMcpCall_WhenBothModesAreConfigured_ShouldBothRunTheCapability_AC4_8()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        fixture.Provider.EnqueueToolCall(AiProviderId.Anthropic, DummyCapabilities.ListItemsName, "{\"label\":\"x\"}");
        fixture.Provider.EnqueueText(AiProviderId.Anthropic, "Here are the items.");

        var turn = await HttpResponses.JsonAsync(await scenario.SendChatMessageAsync("List my items"));
        var mcpAnswer = await scenario.CallMcpToolAsync(scenario.McpToken(connectionId), DummyCapabilities.ListItemsName, new { label = "x" });
        var mcpText = mcpAnswer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? string.Empty;

        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.Completed, turn["turnState"]?.GetValue<string>()),
            () => Assert.Null(mcpAnswer["error"]),
            () => Assert.Contains(DummyCapabilities.ListedLabel, mcpText, StringComparison.Ordinal));
    }
}
