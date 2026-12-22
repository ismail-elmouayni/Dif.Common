using System.Net;
using System.Net.Http.Json;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>A validation-level capability is never run on the model's word: the turn waits for the user, and the MCP client is refused with confirmation_required.</summary>
public sealed class ConfirmationThroughHttpTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task SendMessage_WhenActionNeedsConfirmation_ShouldReturnAwaitingConfirmationWithTheAction_AC5()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        fixture.Provider.EnqueueToolCall(AiProviderId.Anthropic, DummyCapabilities.RenameItemName, "{\"label\":\"New\"}");
        fixture.Provider.EnqueueText(AiProviderId.Anthropic, "Please confirm the rename.");

        var turn = await HttpResponses.JsonAsync(await scenario.SendChatMessageAsync("Rename the item"));
        var confirmation = turn["messages"]!.AsArray().FirstOrDefault(message => message!["kind"]!.GetValue<string>() == AiNames.MessageKinds.Confirmation);

        Assert.Multiple(
            () => Assert.Equal(AiNames.TurnStates.AwaitingConfirmation, turn["turnState"]?.GetValue<string>()),
            () => Assert.NotNull(confirmation),
            () => Assert.NotNull(confirmation?["actionId"]));
    }

    [Fact]
    public async Task DecideAction_WhenApprovedByTheUser_ShouldSucceedTheAction_AC5_3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var actionId = await ProposeRenameAsync(scenario);

        var decision = await scenario.Client().PostAsJsonAsync(ActionRoute(scenario, actionId), new DecideAiActionRequest(Approve: true, AttestAccuracy: true));
        var decided = await HttpResponses.JsonAsync(decision);

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, decision.StatusCode),
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, decided["status"]?.GetValue<string>()));
    }

    [Fact]
    public async Task DecideAction_WhenDecidedAgain_ShouldReplayTheSameOutcome_AC5_3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var actionId = await ProposeRenameAsync(scenario);
        await scenario.Client().PostAsJsonAsync(ActionRoute(scenario, actionId), new DecideAiActionRequest(Approve: true, AttestAccuracy: true));

        var replay = await scenario.Client().PostAsJsonAsync(ActionRoute(scenario, actionId), new DecideAiActionRequest(Approve: true, AttestAccuracy: true));
        var replayed = await HttpResponses.JsonAsync(replay);

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, replay.StatusCode),
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, replayed["status"]?.GetValue<string>()));
    }

    [Fact]
    public async Task ToolsCall_WhenTheCapabilityNeedsConfirmation_ShouldRefuseWithConfirmationRequired_AC5_1()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();

        var answer = await scenario.CallMcpToolAsync(scenario.McpToken(connectionId), DummyCapabilities.RenameItemName, new { label = "New" });
        var text = answer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? string.Empty;

        Assert.Multiple(
            () => Assert.Null(answer["error"]),
            () => Assert.Contains("confirmation_required", text, StringComparison.Ordinal));
    }

    private static string ActionRoute(AiTestHostScenario scenario, string actionId) => $"/tenants/{scenario.TenantId}/ai/actions/{actionId}/decision";

    private async Task<string> ProposeRenameAsync(AiTestHostScenario scenario)
    {
        var provider = fixture.Provider;
        provider.EnqueueToolCall(AiProviderId.Anthropic, DummyCapabilities.RenameItemName, "{\"label\":\"New\"}");
        provider.EnqueueText(AiProviderId.Anthropic, "Please confirm the rename.");
        var turn = await HttpResponses.JsonAsync(await scenario.SendChatMessageAsync("Rename the item"));
        return turn["messages"]!.AsArray().Single(message => message!["kind"]!.GetValue<string>() == AiNames.MessageKinds.Confirmation)!["actionId"]!.GetValue<string>();
    }
}
