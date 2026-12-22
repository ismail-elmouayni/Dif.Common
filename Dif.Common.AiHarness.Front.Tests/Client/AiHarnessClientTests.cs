using System.Globalization;
using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Front.Tests.Client;

/// <summary>The HTTP behaviour of <see cref="AiHarnessClient"/> over a stub handler: routes, bodies, answers and failures.</summary>
public sealed class AiHarnessClientTests
{
    private const string _providersJson =
        """[{"provider":"Anthropic","displayName":"Claude","keyPageUrl":"https://console.example/keys","keyPrefixHint":"sk-ant-","billingNotice":"Billed by the provider."}]""";

    private const string _turnJson = """{"messages":[],"turnState":"completed","notice":null}""";

    private readonly AiHarnessClientFixture _fixture = new();

    [Fact]
    public async Task ListProvidersAsync_WhenAnswered_ShouldGetProvidersRouteAndParseThem()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, _providersJson);

        var result = await scenario.ActAsync(client => client.ListProvidersAsync());

        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("GET /ai/providers", scenario.RequestLine),
            () => Assert.Equal("Claude", result.Value![0].DisplayName));
    }

    [Fact]
    public async Task SaveConnectionAsync_WhenCalled_ShouldPutEscapedProviderWithTheKeyInTheBody()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, "{}");
        var request = new SaveAiConnectionRequest("sk-test", "model-a", 1000, AcceptDataSharing: true);

        await scenario.ActAsync(client => client.SaveConnectionAsync("a b", request));

        Assert.Multiple(
            () => Assert.Equal("PUT /ai/connections/a%20b", scenario.RequestLine),
            () => Assert.Contains("\"apiKey\":\"sk-test\"", scenario.RequestBody, StringComparison.Ordinal),
            () => Assert.Contains("\"acceptDataSharing\":true", scenario.RequestBody, StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetPolicyAsync_WhenNoSegmentIsSet_ShouldUseTheCompaniesRoute()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, "{}");

        await scenario.ActAsync(client => client.GetPolicyAsync(AiHarnessClientFixture.TenantId));

        Assert.Equal($"GET /companies/{AiHarnessClientFixture.TenantId:D}/ai/policy", scenario.RequestLine);
    }

    [Fact]
    public async Task GetPolicyAsync_WhenHostSetsAnotherSegment_ShouldUseTheHostSegment()
    {
        var scenario = _fixture.CreateClient().WithTenantSegment("organizations").WithAnswer(HttpStatusCode.OK, "{}");

        await scenario.ActAsync(client => client.GetPolicyAsync(AiHarnessClientFixture.TenantId));

        Assert.Equal($"GET /organizations/{AiHarnessClientFixture.TenantId:D}/ai/policy", scenario.RequestLine);
    }

    [Fact]
    public async Task ListActionsAsync_WhenFiltersAreSet_ShouldSendOnlyTheFilterParameters()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, """{"items":[],"totalCount":0,"page":2,"pageSize":10}""");

        await scenario.ActAsync(client => client.ListActionsAsync(AiHarnessClientFixture.TenantId, page: 2, pageSize: 10, accessMode: "Mcp", withFindings: true));

        Assert.Equal(
            $"GET /companies/{AiHarnessClientFixture.TenantId:D}/ai/actions?page=2&pageSize=10&accessMode=Mcp&withFindings=true",
            scenario.RequestLine);
    }

    [Fact]
    public async Task ListActionsAsync_WhenNoFilterIsSet_ShouldOmitTheFilterParameters()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, """{"items":[],"totalCount":0,"page":1,"pageSize":20}""");

        await scenario.ActAsync(client => client.ListActionsAsync(AiHarnessClientFixture.TenantId));

        Assert.Equal($"GET /companies/{AiHarnessClientFixture.TenantId:D}/ai/actions?page=1&pageSize=20", scenario.RequestLine);
    }

    [Fact]
    public async Task StartConversationAsync_WhenNoProvider_ShouldPostWithoutBody()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.Created, """{"id":"6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f41"}""");

        var result = await scenario.ActAsync(client => client.StartConversationAsync(AiHarnessClientFixture.TenantId));

        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.StartsWith("POST ", scenario.RequestLine, StringComparison.Ordinal),
            () => Assert.Null(scenario.RequestBody));
    }

    [Fact]
    public async Task StartConversationAsync_WhenProviderIsChosen_ShouldSendItInTheBody()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.Created, "{}");

        await scenario.ActAsync(client => client.StartConversationAsync(AiHarnessClientFixture.TenantId, "LocalCompta"));

        Assert.Equal("{\"provider\":\"LocalCompta\"}", scenario.RequestBody);
    }

    [Fact]
    public async Task SendMessageAsync_WhenCalled_ShouldPostTheTextAndParseTheTurn()
    {
        var conversationId = Guid.Parse("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f42");
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, _turnJson);

        var result = await scenario.ActAsync(client => client.SendMessageAsync(AiHarnessClientFixture.TenantId, conversationId, "Bonjour"));

        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("completed", result.Value!.TurnState),
            () => Assert.Equal($"POST /companies/{AiHarnessClientFixture.TenantId:D}/ai/conversations/{conversationId:D}/messages", scenario.RequestLine),
            () => Assert.Equal("{\"text\":\"Bonjour\"}", scenario.RequestBody));
    }

    [Fact]
    public async Task ListMessagesAsync_WhenAfterGiven_ShouldSendItAsTheIsoInstantInTheQuery()
    {
        var conversationId = Guid.NewGuid();
        var since = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, """{"items":[],"totalCount":0,"page":1,"pageSize":50}""");

        await scenario.ActAsync(client => client.ListMessagesAsync(AiHarnessClientFixture.TenantId, conversationId, after: since));

        var expected = $"GET /companies/{AiHarnessClientFixture.TenantId:D}/ai/conversations/{conversationId:D}/messages?page=1&pageSize=50&after="
            + Uri.EscapeDataString(since.ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal(expected, scenario.RequestLine);
    }

    [Fact]
    public async Task DeleteConnectionAsync_WhenNoContent_ShouldBeSuccess()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.NoContent);

        var result = await scenario.ActAsync(client => client.DeleteConnectionAsync("Anthropic"));

        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(HttpStatusCode.NoContent, result.StatusCode),
            () => Assert.Equal("DELETE /ai/connections/Anthropic", scenario.RequestLine));
    }

    [Fact]
    public async Task GetTenantStatusAsync_WhenForbidden_ShouldReturnTheSafeMessageAndNoValue()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.Forbidden, """{"title":"Forbidden","message":"Not a member."}""");

        var result = await scenario.ActAsync(client => client.GetTenantStatusAsync(AiHarnessClientFixture.TenantId));

        Assert.Multiple(
            () => Assert.True(result.IsForbidden),
            () => Assert.False(result.IsSuccess),
            () => Assert.Equal("Not a member.", result.Message),
            () => Assert.Null(result.Value));
    }

    [Fact]
    public async Task SaveConnectionAsync_WhenValidationFails_ShouldReturnFieldErrorsAndCode()
    {
        var scenario = _fixture.CreateClient().WithAnswer(
            HttpStatusCode.BadRequest,
            """{"errors":{"apiKey":["The key is required."]},"code":"key_required"}""");

        var result = await scenario.ActAsync(client => client.SaveConnectionAsync("Anthropic", new SaveAiConnectionRequest(null, null, null, false)));

        Assert.Multiple(
            () => Assert.True(result.IsValidationFailure),
            () => Assert.Equal("The key is required.", result.FieldErrors["apiKey"][0]),
            () => Assert.Equal("key_required", result.ErrorCode),
            () => Assert.False(result.IsUnreachable));
    }

    [Fact]
    public async Task ListMcpConnectionsAsync_WhenConflict_ShouldReportConflictWithoutThrowing()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.Conflict, "not json");

        var result = await scenario.ActAsync(client => client.ListMcpConnectionsAsync());

        Assert.Multiple(
            () => Assert.True(result.IsConflict),
            () => Assert.Null(result.Message));
    }

    [Fact]
    public async Task GetMcpServerInfoAsync_WhenTheNetworkFails_ShouldReturnUnreachableResult()
    {
        var scenario = _fixture.CreateClient().WithFailure(new HttpRequestException("network down"));

        var result = await scenario.ActAsync(client => client.GetMcpServerInfoAsync());

        Assert.Multiple(
            () => Assert.True(result.IsUnreachable),
            () => Assert.Equal(HttpStatusCode.ServiceUnavailable, result.StatusCode),
            () => Assert.False(result.IsSuccess));
    }

    [Fact]
    public async Task RevokeMcpConnectionAsync_WhenTheNetworkFails_ShouldReturnUnreachableResult()
    {
        var scenario = _fixture.CreateClient().WithFailure(new HttpRequestException("network down"));

        var result = await scenario.ActAsync(client => client.RevokeMcpConnectionAsync(Guid.NewGuid()));

        Assert.True(result.IsUnreachable);
    }

    [Fact]
    public async Task SendMessageAsync_WhenTheTurnExceedsTheTimeout_ShouldReturnUnreachableResult()
    {
        var scenario = _fixture.CreateClient().WithoutAnswer().WithTurnTimeout(TimeSpan.FromMilliseconds(50));

        var result = await scenario.ActAsync(client => client.SendMessageAsync(AiHarnessClientFixture.TenantId, Guid.NewGuid(), "Bonjour"));

        Assert.Multiple(
            () => Assert.True(result.IsUnreachable),
            () => Assert.Null(result.Value));
    }

    [Fact]
    public async Task ListModelsAsync_WhenTheCallerCancels_ShouldThrowCancellation()
    {
        var scenario = _fixture.CreateClient().WithoutAnswer();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scenario.ActAsync(client => client.ListModelsAsync(cancellation.Token)));
    }

    [Fact]
    public async Task GetMcpServerInfoAsync_WhenAnswered_ShouldParseTheServerInfo()
    {
        var scenario = _fixture.CreateClient().WithAnswer(HttpStatusCode.OK, """{"serverUrl":"https://mcp.example/mcp","enabled":true}""");

        var result = await scenario.ActAsync(client => client.GetMcpServerInfoAsync());

        Assert.Multiple(
            () => Assert.Equal("GET /ai/mcp/info", scenario.RequestLine),
            () => Assert.True(result.Value!.Enabled),
            () => Assert.Equal("https://mcp.example/mcp", result.Value!.ServerUrl));
    }
}
