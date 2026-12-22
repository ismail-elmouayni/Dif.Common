using System.Net;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Simulation;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>A chat turn with the simulated provider runs the dummy capability through the tool-call loop, with the tenant from the context.</summary>
public sealed class ChatSimulatedProviderTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task SendMessage_WhenProviderCallsTheDummyCapability_ShouldReturnItsResultAndTheAnswer_AC2_2()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        fixture.Provider.EnqueueToolCall(AiProviderId.Anthropic, DummyCapabilities.ListItemsName, "{\"label\":\"x\"}");
        fixture.Provider.EnqueueText(AiProviderId.Anthropic, "The items are alpha and beta.");

        var response = await scenario.SendChatMessageAsync("What items do I have?");
        var turn = await HttpResponses.JsonAsync(response);
        var messages = turn["messages"]!.AsArray();
        var toolResult = messages.Single(message => message!["kind"]!.GetValue<string>() == AiNames.MessageKinds.ToolResult)!;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(AiNames.TurnStates.Completed, turn["turnState"]?.GetValue<string>()),
            () => Assert.Contains(DummyCapabilities.ListedLabel, toolResult["content"]!.GetValue<string>(), StringComparison.Ordinal),
            () => Assert.Equal("The items are alpha and beta.", messages[messages.Count - 1]!["content"]!.GetValue<string>()));
    }

    [Fact]
    public async Task SendMessage_WhenToolArgumentsNameAnotherTenant_ShouldRunForTheContextTenantOnly_AC2_4()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var otherTenant = Guid.NewGuid();
        fixture.Provider.EnqueueToolCall(AiProviderId.Anthropic, DummyCapabilities.ListItemsName, $"{{\"label\":\"x\",\"tenantId\":\"{otherTenant}\"}}");
        fixture.Provider.EnqueueText(AiProviderId.Anthropic, "Done.");

        var turn = await HttpResponses.JsonAsync(await scenario.SendChatMessageAsync("List my items for the other tenant"));
        var toolResult = turn["messages"]!.AsArray().Single(message => message!["kind"]!.GetValue<string>() == AiNames.MessageKinds.ToolResult)!["content"]!.GetValue<string>();

        Assert.Multiple(
            () => Assert.DoesNotContain(otherTenant.ToString(), toolResult, StringComparison.OrdinalIgnoreCase),
            () => Assert.Contains(scenario.TenantId.ToString(), toolResult, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SendMessage_WhenProviderFails_ShouldReturnTheProviderErrorState_AC3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        fixture.Provider.EnqueueError(AiProviderId.Anthropic, Dif.Common.AiHarness.Application.Providers.AiProviderErrorKind.Other);

        var turn = await HttpResponses.JsonAsync(await scenario.SendChatMessageAsync("Hello"));

        Assert.Equal(AiNames.TurnStates.ProviderError, turn["turnState"]?.GetValue<string>());
    }
}
