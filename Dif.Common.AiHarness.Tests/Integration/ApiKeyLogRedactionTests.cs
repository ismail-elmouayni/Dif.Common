
namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// AC-3.2: the API key never reaches a log, even when the provider echoes it in its error body. Every log of the host is captured (all levels) while the
/// key is saved, tested, used to list the models, and used by a chat turn that the provider fails.
/// </summary>
public sealed class ApiKeyLogRedactionTests(AiKeyLogsFixture fixture) : IClassFixture<AiKeyLogsFixture>
{
    [Fact]
    public async Task ApiKey_WhenSavedTestedListedAndProviderEchoesIt_ShouldNeverAppearInAnyLogStateOrException_AC3_2()
    {
        var scenario = fixture.Scenario().Arrange();

        // Save (lists the models with the key), then the ready flow: save again, test with a valid completion.
        fixture.AcceptModelListing();
        await scenario.SaveAnthropicKeyAsync();
        fixture.AcceptModelListing().AcceptConnectionTest();
        await scenario.ReadyForAiAsync();

        fixture.RefuseNextCallEchoingTheKey();
        var listed = await scenario.Client().GetAsync("/ai/connections/Anthropic/models");
        var listedBody = await listed.Content.ReadAsStringAsync();

        fixture.RefuseNextCallEchoingTheKey();
        var turn = await scenario.SendChatMessageAsync("List my items");
        var turnBody = await turn.Content.ReadAsStringAsync();

        fixture.RefuseNextCallEchoingTheKey();
        var tested = await scenario.Client().PostAsync("/ai/connections/Anthropic/test", null);
        var testedBody = await tested.Content.ReadAsStringAsync();

        var audit = string.Join('\n', fixture.Audit.Records.Select(record => $"{record.Action} {record.EntityId} {record.DetailsJson}"));
        var logs = fixture.Logs.ToList();
        Assert.Multiple(
            () => Assert.DoesNotContain(AiTestHostScenario.ApiKey, testedBody, StringComparison.Ordinal),
            () => Assert.DoesNotContain(AiTestHostScenario.ApiKey, listedBody, StringComparison.Ordinal),
            () => Assert.DoesNotContain(AiTestHostScenario.ApiKey, turnBody, StringComparison.Ordinal),
            () => Assert.DoesNotContain(AiTestHostScenario.ApiKey, audit, StringComparison.Ordinal),
            () => Assert.Contains(logs, log => log.Message.Contains("Provider answer", StringComparison.Ordinal)),
            () => Assert.All(logs, log => Assert.DoesNotContain(AiTestHostScenario.ApiKey, log.AllText, StringComparison.Ordinal)));
    }
}
