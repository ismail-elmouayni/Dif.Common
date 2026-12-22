using System.Net;
using System.Net.Http.Json;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>The API key mode over HTTP: save, test, list models and delete, with the key never returned, logged or audited.</summary>
public sealed class ApiKeyEndpointTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task SaveApiKey_WhenValid_ShouldReturnOnlyTheHintAndNeverTheKey_AC3_1()
    {
        var scenario = fixture.Scenario().Arrange();

        var response = await scenario.SaveAnthropicKeyAsync();
        var body = await response.Content.ReadAsStringAsync();
        var json = System.Text.Json.Nodes.JsonNode.Parse(body)!;

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(AiTestHostScenario.ApiKeyHint, json["keyHint"]?.GetValue<string>()),
            () => Assert.DoesNotContain(AiTestHostScenario.ApiKey, body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SaveApiKey_WhenValid_ShouldNotWriteTheKeyToTheAuditLog_AC3_2()
    {
        var scenario = fixture.Scenario().Arrange();

        await scenario.SaveAnthropicKeyAsync();
        var audit = string.Join('\n', fixture.Audit.Records.Select(record => $"{record.Action} {record.EntityId} {record.DetailsJson}"));

        Assert.DoesNotContain(AiTestHostScenario.ApiKey, audit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveApiKey_WhenSavedButNotTested_ShouldExposeTheConnectingState_AC3()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.SaveAnthropicKeyAsync();

        var json = await HttpResponses.JsonAsync(await scenario.Client().GetAsync("/ai/connections"));

        Assert.Equal(AiNames.ConnectionStatuses.Connecting, json[0]?["status"]?.GetValue<string>());
    }

    [Fact]
    public async Task TestConnection_WhenKeySaved_ShouldReportConnectedInTheList_AC3()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.SaveAnthropicKeyAsync();

        var test = await scenario.Client().PostAsync("/ai/connections/Anthropic/test", null);
        var testJson = await HttpResponses.JsonAsync(test);
        var listed = await HttpResponses.JsonAsync(await scenario.Client().GetAsync("/ai/connections"));

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, test.StatusCode),
            () => Assert.Equal(AiNames.ConnectionStatuses.Connected, testJson["status"]?.GetValue<string>()),
            () => Assert.Equal(AiNames.ConnectionStatuses.Connected, listed[0]?["status"]?.GetValue<string>()),
            () => Assert.Equal(AiTestHostScenario.ApiKeyHint, listed[0]?["keyHint"]?.GetValue<string>()));
    }

    [Fact]
    public async Task ListModels_WhenKeySaved_ShouldReturnTheProviderModels_AC3()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.SaveAnthropicKeyAsync();

        var response = await scenario.Client().GetAsync("/ai/connections/Anthropic/models");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Contains("claude-sonnet-5-5", body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task DeleteConnection_WhenKeySaved_ShouldRemoveTheConnection_AC3()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.SaveAnthropicKeyAsync();

        var deleted = await scenario.Client().DeleteAsync("/ai/connections/Anthropic");
        var remaining = await (await scenario.Client().GetAsync("/ai/connections")).Content.ReadAsStringAsync();

        Assert.Multiple(
            () => Assert.True(deleted.IsSuccessStatusCode),
            () => Assert.DoesNotContain("\"provider\"", remaining, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SaveApiKey_WhenNoBearerToken_ShouldBeRefused_AC4_8()
    {
        var response = await fixture.CreateClient().PutAsJsonAsync(
            "/ai/connections/Anthropic",
            new { apiKey = AiTestHostScenario.ApiKey, modelId = "claude-sonnet-5-5", monthlyTokenBudget = (int?)null, acceptDataSharing = true });

        Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
    }
}
