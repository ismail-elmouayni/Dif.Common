using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.TestHost;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// The MCP authorization of the test host beyond the shared contract: client registration limits, the consent tenant choice, the filtered tools list,
/// the re-checked tools call, revocation and suspension on the next call, the rate limit and the token isolation. Tokens come from
/// <see cref="TestBearer"/>; the authorization server is the in-memory one.
/// </summary>
public sealed class McpAuthorizationTests(AiTestHostFixture fixture) : IClassFixture<AiTestHostFixture>
{
    [Fact]
    public async Task RegisterClient_WhenMoreRedirectUrisThanTheLimit_ShouldRefuse_AC4_7()
    {
        var uris = Enumerable.Range(1, 6).Select(index => $"http://localhost/cb{index}").ToArray();

        var response = await new AiTestHostScenario(fixture).RegisterClientResponseAsync(uris);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConsentView_WhenShown_ShouldOfferOnlyTheTenantsTheDirectoryListsForTheUser_AC4_2()
    {
        var scenario = fixture.Scenario().Arrange();
        var otherTenant = Guid.NewGuid();
        fixture.Membership.Grant(scenario.Subject, otherTenant, new AiMemberRights(CanRead: true, CanWrite: false, IsImpersonating: false));
        var clientId = await scenario.RegisterClientAsync();

        var view = await scenario.ViewConsentAsync(clientId);
        var offered = view!.Tenants.Select(tenant => tenant.TenantId).ToList();

        Assert.Multiple(
            () => Assert.Equal(clientId, view.ClientId),
            () => Assert.Contains(scenario.TenantId, offered),
            () => Assert.DoesNotContain(otherTenant, offered));
    }

    [Fact]
    public async Task Grant_WhenTheChosenTenantIsNotTheUsers_ShouldNotCreateAConnection_AC4_2()
    {
        var scenario = fixture.Scenario().Arrange();
        var clientId = await scenario.RegisterClientAsync();
        var foreignTenant = Guid.NewGuid();

        var result = await scenario.TryGrantAsync(clientId, foreignTenant);

        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.DoesNotContain(fixture.McpConnections.Connections, connection => connection.UserId == scenario.UserId && connection.TenantId == foreignTenant));
    }

    [Fact]
    public async Task ToolsList_WhenMemberHasNoWriteRight_ShouldListOnlyTheReadCapabilities_AC4_3()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        fixture.Membership.Grant(scenario.Subject, scenario.TenantId, new AiMemberRights(CanRead: true, CanWrite: false, IsImpersonating: false));

        var names = ToolNames(await scenario.ListToolsAsync(scenario.McpToken(connectionId)));

        Assert.Multiple(
            () => Assert.Contains(DummyCapabilities.ListItemsName, names),
            () => Assert.DoesNotContain(DummyCapabilities.RenameItemName, names));
    }

    [Fact]
    public async Task ToolsCall_WhenMemberIsRemoved_ShouldRefuseOnTheNextCall_AC4_5()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var token = scenario.McpToken(connectionId);
        var before = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });
        fixture.Membership.Remove(scenario.Subject, scenario.TenantId);

        var after = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });

        Assert.Multiple(
            () => Assert.Contains(DummyCapabilities.ListedLabel, ToolText(before), StringComparison.Ordinal),
            () => Assert.Contains(AiMcpRefusalCodes.TenantAccessLost, ToolText(after), StringComparison.Ordinal));
    }

    [Fact]
    public async Task ToolsCall_WhenUserRevokedTheConnection_ShouldRefuseWithConnectionRevokedOnTheNextCall_AC4_5()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var token = scenario.McpToken(connectionId);
        await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });

        var revoked = await scenario.RevokeMcpConnectionAsync(connectionId);
        var after = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });

        Assert.Multiple(
            () => Assert.True(revoked.IsSuccessStatusCode),
            () => Assert.Contains(AiMcpRefusalCodes.ConnectionRevoked, ToolText(after), StringComparison.Ordinal));
    }

    [Fact]
    public async Task ToolsCall_WhenAssistantIsSuspended_ShouldRefuseOnTheNextCall_AC4_5()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var token = scenario.McpToken(connectionId);
        await scenario.Client().PostAsync($"/tenants/{scenario.TenantId}/ai/policy/suspend", null);

        var after = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });

        Assert.Contains(AiMcpRefusalCodes.AssistantSuspended, ToolText(after), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ToolsCall_WhenCallsExceedThePerConnectionRate_ShouldRefuseWithRateLimited_AC4_7()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var token = scenario.McpToken(connectionId);
        for (var call = 0; call < 60; call++)
        {
            await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });
        }

        var refused = await scenario.CallMcpToolAsync(token, DummyCapabilities.ListItemsName, new { label = "x" });

        Assert.Contains(AiMcpRefusalCodes.RateLimited, ToolText(refused), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mcp_WhenTokenHasNoConnection_ShouldBeChallengedWithTheResourceMetadata_AC4_2()
    {
        var scenario = fixture.Scenario();
        var hostOnlyToken = TestBearer.IssueForUser(scenario.UserId);

        var answer = await scenario.PostMcpAsync(hostOnlyToken, "tools/list", new { });

        Assert.Multiple(
            () => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode),
            () => Assert.Contains("resource_metadata", answer.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task HostRoute_WhenAnMcpTokenIsPresented_ShouldBeRefused_AC4_2()
    {
        var scenario = await fixture.Scenario().Arrange().ReadyForAiAsync();
        var connectionId = await scenario.GrantMcpConnectionAsync();
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", scenario.McpToken(connectionId));

        var response = await client.GetAsync("/ai/providers");

        Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
    }

    private static IReadOnlyList<string> ToolNames(JsonNode answer) =>
        answer["result"]!["tools"]!.AsArray().Select(tool => tool!["name"]!.GetValue<string>()).ToList();

    private static string ToolText(JsonNode answer) =>
        answer["result"]?["content"]?[0]?["text"]?.GetValue<string>() ?? answer.ToJsonString();
}

/// <summary>The stable MCP refusal codes the tests assert on (the wire values of <see cref="McpRefusalCodes"/>).</summary>
public static class AiMcpRefusalCodes
{
    public const string TenantAccessLost = McpRefusalCodes.TenantAccessLost;
    public const string ConnectionRevoked = McpRefusalCodes.ConnectionRevoked;
    public const string AssistantSuspended = McpRefusalCodes.AssistantSuspended;
    public const string RateLimited = McpRefusalCodes.RateLimited;
}
