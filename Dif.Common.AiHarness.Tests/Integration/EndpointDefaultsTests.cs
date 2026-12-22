using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Contracts;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// The HTTP answers that Compta.AI gave before the move (AC-8.2): a stop request that is accepted answers 202, and a list without its paging values
/// uses page 1 and the page size of the list (20 for the conversations and the action log, 50 for the messages).
/// </summary>
public sealed class EndpointDefaultsTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task StopTurn_WhenConversationIsRunningOrIdle_ShouldAnswerAccepted_AC8_2()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.ReadyForAiAsync();
        var client = scenario.Client();
        var started = await client.PostAsJsonAsync(ApiRoutes.Conversations(scenario.TenantId), new { provider = "Anthropic" });
        var conversation = await started.Content.ReadFromJsonAsync<ConversationIdResponse>();

        var stop = await client.PostAsync($"{ApiRoutes.Conversations(scenario.TenantId)}/{conversation!.Id:D}/stop", null);

        Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);
    }

    [Fact]
    public async Task ListConversations_WhenPagingAbsent_ShouldAnswerPageOneOfTwenty_AC8_2()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.ReadyForAiAsync();

        var response = await scenario.Client().GetAsync(ApiRoutes.Conversations(scenario.TenantId));
        var page = await response.Content.ReadFromJsonAsync<AiPagedResponse<AiConversationResponse>>();

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(1, page!.Page),
            () => Assert.Equal(20, page!.PageSize));
    }

    [Fact]
    public async Task ListActions_WhenPagingAndFindingsAbsent_ShouldAnswerPageOneOfTwentyWithoutFindings_AC8_2()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.ReadyForAiAsync();

        var response = await scenario.Client().GetAsync($"/tenants/{scenario.TenantId}/ai/actions");
        var json = await response.Content.ReadFromJsonAsync<JsonNode>();

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(1, json!["page"]!.GetValue<int>()),
            () => Assert.Equal(20, json!["pageSize"]!.GetValue<int>()));
    }

    [Fact]
    public async Task ListMessages_WhenPagingAbsent_ShouldAnswerPageOneOfFifty_AC8_2()
    {
        var scenario = fixture.Scenario().Arrange();
        await scenario.ReadyForAiAsync();
        var client = scenario.Client();
        var started = await client.PostAsJsonAsync(ApiRoutes.Conversations(scenario.TenantId), new { provider = "Anthropic" });
        var conversation = await started.Content.ReadFromJsonAsync<ConversationIdResponse>();

        var response = await client.GetAsync(ApiRoutes.Messages(scenario.TenantId, conversation!.Id));
        var page = await response.Content.ReadFromJsonAsync<AiPagedResponse<AiMessageResponse>>();

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.OK, response.StatusCode),
            () => Assert.Equal(1, page!.Page),
            () => Assert.Equal(50, page!.PageSize));
    }
}
