using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Simulation;
using Dif.Common.AiHarness.TestHost;
using Dif.Common.AiHarness.Testing.Host;
using Dif.Common.AiHarness.Testing.Stores;
using FluentResults;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dif.Common.AiHarness.Tests.Integration;

/// <summary>
/// Boots the TestHost on an in-memory test server. One fixture per test class; every scenario uses its own user and tenant, so classes never see
/// each other's rows. The fixture owns the host fakes, the simulated provider and the scenario builder; test classes only arrange and act.
/// </summary>
public class AiTestHostFixture : WebApplicationFactory<Program>
{
    public const string McpAudience = "http://localhost/mcp";

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    public ScriptedAiProviderStore Provider => Services.GetRequiredService<ScriptedAiProviderStore>();

    public FakeAiMembership Membership => Services.GetRequiredService<FakeAiMembership>();

    public FakeAiTenantDirectory Directory => Services.GetRequiredService<FakeAiTenantDirectory>();

    public InMemoryAiAuditStore Audit => Services.GetRequiredService<InMemoryAiAuditStore>();

    public InMemoryAiMcpConnectionStore McpConnections => Services.GetRequiredService<InMemoryAiMcpConnectionStore>();

    public AiTestHostScenario Scenario() => new(this);

    /// <summary>Runs a function in a scope of the host, for the scoped services (the consent flow, the stores through their ports).</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }
}

/// <summary>
/// Arranges one user, one tenant and their membership. Defaults make a valid member with read and write rights; a test states only what differs.
/// </summary>
public sealed class AiTestHostScenario(AiTestHostFixture fixture)
{
    public const string ApiKey = "sk-ant-api03-integration-test-9876";
    public const string ApiKeyHint = "9876";

    public Guid UserId { get; } = Guid.NewGuid();

    public Guid TenantId { get; } = Guid.NewGuid();

    public string Subject => TestIdentity.SubjectOf(UserId);

    private string _tenantName = "Integration tenant";
    private AiMemberRights _rights = new(CanRead: true, CanWrite: true, IsImpersonating: false);
    private bool _member = true;

    public AiTestHostScenario WithRights(AiMemberRights rights)
    {
        _rights = rights;
        return this;
    }

    public AiTestHostScenario WithoutMembership()
    {
        _member = false;
        return this;
    }

    public AiTestHostScenario WithTenantName(string name)
    {
        _tenantName = name;
        return this;
    }

    /// <summary>Makes the user a member of the tenant and lists the tenant among the accessible ones (no membership, no access).</summary>
    public AiTestHostScenario Arrange()
    {
        fixture.Provider.Reset();
        if (_member)
        {
            fixture.Membership.Grant(Subject, TenantId, _rights);
        }

        fixture.Directory.Add(Subject, TenantId, _tenantName, canAdministrate: _rights.CanWrite);
        return this;
    }

    public HttpClient Client() => fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
        .WithBearer(TestBearer.IssueForUser(UserId));

    /// <summary>Saves the user's Anthropic key through the API (the only way the key enters the host).</summary>
    public Task<HttpResponseMessage> SaveAnthropicKeyAsync(string key = ApiKey) =>
        Client().PutAsJsonAsync("/ai/connections/Anthropic", new { apiKey = key, modelId = "claude-sonnet-5-5", monthlyTokenBudget = (int?)null, acceptDataSharing = true });

    /// <summary>
    /// Makes the tenant ready for AI: the key is saved and tested (the connection becomes Connected), and the tenant policy allows the Anthropic
    /// provider, the Catalog read capabilities and external MCP clients. Without this the default policy refuses everything (AC-5.4).
    /// </summary>
    public async Task<AiTestHostScenario> ReadyForAiAsync()
    {
        await ResponseChecks.SucceededAsync(await SaveAnthropicKeyAsync());
        await ResponseChecks.SucceededAsync(await Client().PostAsync("/ai/connections/Anthropic/test", null));
        await ResponseChecks.SucceededAsync(await Client().PostAsync("/ai/connections/Anthropic/activate", null));
        var policy = await Client().PutAsJsonAsync($"/tenants/{TenantId}/ai/policy", new
        {
            enabled = true,
            allowedProviders = new[] { "Anthropic" },
            rules = new[]
            {
                new { family = DummyCapabilities.Catalog.Name, level = "Read", decision = "Allowed" },
                new { family = DummyCapabilities.Catalog.Name, level = "Validate", decision = "RequireConfirmation" },
            },
            allowExternalMcpClients = true,
        });
        await ResponseChecks.SucceededAsync(policy);
        return this;
    }

    /// <summary>Starts a conversation on the Anthropic provider (the membership of the tenant is checked first).</summary>
    public Task<HttpResponseMessage> StartConversationAsync() =>
        Client().PostAsJsonAsync(ApiRoutes.Conversations(TenantId), new { provider = "Anthropic" });

    /// <summary>Sends a message to a conversation of the tenant. The conversation may not exist: the membership is checked before the handler.</summary>
    public Task<HttpResponseMessage> SendMessageAsync(Guid conversationId) =>
        Client().PostAsJsonAsync(ApiRoutes.Messages(TenantId, conversationId), new { text = "Hello" });

    /// <summary>The actions waiting for a human confirmation in the tenant.</summary>
    public Task<HttpResponseMessage> PendingActionsAsync() => Client().GetAsync($"/tenants/{TenantId:D}/ai/actions/pending");

    /// <summary>A decision on an action of the tenant. The action may not exist: the membership is checked before the handler.</summary>
    public Task<HttpResponseMessage> DecideActionAsync(Guid actionId) =>
        Client().PostAsJsonAsync($"/tenants/{TenantId:D}/ai/actions/{actionId:D}/decision", new DecideAiActionRequest(Approve: true, AttestAccuracy: true));

    /// <summary>The AI status of the tenant.</summary>
    public Task<HttpResponseMessage> StatusAsync() => Client().GetAsync($"/tenants/{TenantId:D}/ai/status");

    /// <summary>Saves a key with no bearer token: the request is anonymous and must be refused before any handler.</summary>
    public Task<HttpResponseMessage> SaveAnthropicKeyWithoutBearerAsync() =>
        fixture.CreateClient().PutAsJsonAsync(
            "/ai/connections/Anthropic",
            new { apiKey = ApiKey, modelId = "claude-sonnet-5-5", monthlyTokenBudget = (int?)null, acceptDataSharing = true });

    /// <summary>Starts a conversation on the Anthropic provider, then sends one user message in it.</summary>
    public async Task<HttpResponseMessage> SendChatMessageAsync(string text)
    {
        var client = Client();
        var started = await client.PostAsJsonAsync(ApiRoutes.Conversations(TenantId), new { provider = "Anthropic" });
        started.EnsureSuccessStatusCode();
        var conversation = await started.Content.ReadFromJsonAsync<ConversationIdResponse>();
        return await client.PostAsJsonAsync(ApiRoutes.Messages(TenantId, conversation!.Id), new { text });
    }

    /// <summary>Grants an MCP connection through the consent flow: client registration, then the grant the consent page calls.</summary>
    public async Task<Guid> GrantMcpConnectionAsync(string[]? scopes = null)
    {
        var clientId = await RegisterClientAsync();
        return (await TryGrantAsync(clientId, TenantId, scopes)).Value;
    }

    /// <summary>Registers an MCP client through the registration endpoint (RFC 7591) and returns the client id; the response is the caller's answer.</summary>
    public async Task<string> RegisterClientAsync(string[]? redirectUris = null)
    {
        var response = await RegisterClientResponseAsync(redirectUris ?? ["http://localhost/callback"]);
        return (await response.Content.ReadFromJsonAsync<RegisteredClientResponse>())!.ClientId;
    }

    public async Task<HttpResponseMessage> RegisterClientResponseAsync(string[] redirectUris) =>
        await fixture.CreateClient().PostAsJsonAsync("/connect/register", new { client_name = "Integration client", redirect_uris = redirectUris });

    /// <summary>The consent grant for a tenant the user chose. The result is the flow's own answer: a failure when the tenant is not the user's.</summary>
    public Task<Result<Guid>> TryGrantAsync(string clientId, Guid tenantId, string[]? scopes = null) =>
        fixture.WithScopeAsync(services => services.GetRequiredService<AiMcpConsentFlow>()
            .GrantAsync(UserId, Subject, tenantId, clientId, scopes ?? [AiMcpScopes.Read, AiMcpScopes.Write], CancellationToken.None));

    /// <summary>What the consent page shows: the client and the tenants the directory lists for the user.</summary>
    public Task<McpConsentView?> ViewConsentAsync(string clientId, string[]? scopes = null) =>
        fixture.WithScopeAsync(services => services.GetRequiredService<AiMcpConsentFlow>()
            .ViewAsync(clientId, Subject, scopes ?? [AiMcpScopes.Read, AiMcpScopes.Write], CancellationToken.None));

    /// <summary>Revokes one of the user's MCP connections through the user's own route.</summary>
    public Task<HttpResponseMessage> RevokeMcpConnectionAsync(Guid connectionId) => Client().DeleteAsync($"/ai/mcp/connections/{connectionId:D}");

    /// <summary>The tools list the connection's token sees.</summary>
    public async Task<JsonNode> ListToolsAsync(string token) => await HttpResponses.JsonAsync(await PostMcpAsync(token, "tools/list", new { }));

    /// <summary>The bearer token of an MCP connection, as an AI client holds it after the OAuth flow.</summary>
    public string McpToken(Guid connectionId, string[]? scopes = null) =>
        TestBearer.Issue(Subject, connectionId, AiTestHostFixture.McpAudience, scopes ?? [AiMcpScopes.Read, AiMcpScopes.Write]);

    /// <summary>Sends one JSON-RPC request to the MCP endpoint with the given bearer token (no user session: the MCP client holds only its token).</summary>
    public async Task<HttpResponseMessage> PostMcpAsync(string token, string method, object parameters)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Dif.Common.AiHarness.Mcp.McpProtocol.Path)
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = parameters }),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await fixture.CreateClient().SendAsync(request);
    }

    /// <summary>Calls one MCP tool with the connection's token and returns the JSON-RPC answer.</summary>
    public async Task<JsonNode> CallMcpToolAsync(string token, string toolName, object arguments)
    {
        var response = await PostMcpAsync(token, "tools/call", new { name = toolName, arguments });
        return await HttpResponses.JsonAsync(response);
    }
}

/// <summary>Reads the JSON body of a test host response; MCP answers may arrive as one Server-Sent Events message.</summary>
public static class HttpResponses
{
    public static async Task<JsonNode> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (response.Content.Headers.ContentType?.MediaType != "text/event-stream")
        {
            return JsonNode.Parse(text)!;
        }

        var data = text.Split('\n').Where(line => line.StartsWith("data:", StringComparison.Ordinal)).Select(line => line[5..].Trim()).Last();
        return JsonNode.Parse(data)!;
    }
}

public static class AiMcpScopes
{
    public const string Read = "mcp:read";
    public const string Write = "mcp:write";
}

public static class ApiRoutes
{
    public static string Conversations(Guid tenantId) => $"/tenants/{tenantId}/ai/conversations";

    public static string Messages(Guid tenantId, Guid conversationId) => $"/tenants/{tenantId}/ai/conversations/{conversationId}/messages";
}

public sealed record ConversationIdResponse(Guid Id);

public sealed record RegisteredClientResponse([property: JsonPropertyName("client_id")] string ClientId);

internal static class HttpClientExtensions
{
    public static HttpClient WithBearer(this HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Replace("Bearer ", string.Empty, StringComparison.Ordinal));
        return client;
    }
}

/// <summary>Fails with the status, the URL and the body of a response that did not succeed, so a broken arrangement is diagnosable.</summary>
internal static class ResponseChecks
{
    public static async Task<HttpResponseMessage> SucceededAsync(this Task<HttpResponseMessage> response) => await SucceededAsync(await response);

    public static async Task<HttpResponseMessage> SucceededAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{(int)response.StatusCode} {response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}: {await response.Content.ReadAsStringAsync()}");
        }

        return response;
    }
}
