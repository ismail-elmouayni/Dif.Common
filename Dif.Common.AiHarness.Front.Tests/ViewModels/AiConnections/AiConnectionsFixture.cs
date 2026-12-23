using System.Net;
using Dif.Common.AiHarness.Client;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiConnections;

/// <summary>Owns the account page construction: the scripted routes of the providers, connections, MCP information and local state.</summary>
public sealed class AiConnectionsFixture
{
    public const string LocalProvider = "LocalCompta";

    public AiConnectionsScenario CreatePage() => new();
}

/// <summary>The fluent scenario of the account page: <c>With…</c> scripts the answers, <c>ActAsync</c> runs one action on the page.</summary>
public sealed class AiConnectionsScenario
{
    private readonly AiScriptedHttp _http = new();
    private readonly AiKeyTexts _texts = new();
    private readonly AiViewModelOptions _options = new() { LocalProviderId = AiConnectionsFixture.LocalProvider };
    private AiConnectionsViewModel? _page;

    public AiConnectionsViewModel Page => _page ??= new AiConnectionsViewModel(new AiHarnessClient(_http.Http, new AiHarnessClientOptions()), _texts, _options);

    public IReadOnlyList<AiRecordedRequest> Requests => _http.Requests;

    public AiConnectionsScenario WithProviders(params AiProviderOnboardingResponse[] providers) =>
        Script(() => _http.Answer("GET", "/ai/providers", HttpStatusCode.OK, providers));

    public AiConnectionsScenario WithProvidersNoAnswer() => Script(() => _http.NoAnswer("GET", "/ai/providers"));

    /// <summary>Scripts the connections list; calling it again queues the next answer (a reload after a change).</summary>
    public AiConnectionsScenario WithConnections(params AiConnectionResponse[] connections) =>
        Script(() => _http.Answer("GET", "/ai/connections", HttpStatusCode.OK, connections));

    public AiConnectionsScenario WithConnectionsRejected() =>
        Script(() => _http.Answer("GET", "/ai/connections", HttpStatusCode.InternalServerError, new { message = "Erreur." }));

    public AiConnectionsScenario WithMcpInfo(string serverUrl) =>
        Script(() => _http.Answer("GET", "/ai/mcp/info", HttpStatusCode.OK, new McpServerInfoResponse(serverUrl, true)));

    public AiConnectionsScenario WithLocalStatus(LocalAiStatusResponse status) =>
        Script(() => _http.Answer("GET", AiTestData.TenantPath("/local/status"), HttpStatusCode.OK, status));

    public AiConnectionsScenario WithDeleteAnswer(string provider) =>
        Script(() => _http.Answer("DELETE", $"/ai/connections/{provider}", HttpStatusCode.NoContent));

    public AiConnectionsScenario WithSaveAnswer(string provider, HttpStatusCode status, object body) =>
        Script(() => _http.Answer("PUT", $"/ai/connections/{provider}", status, body));

    public AiConnectionsScenario WithActivateAnswer(string provider, AiConnectionResponse connection) =>
        Script(() => _http.Answer("POST", $"/ai/connections/{provider}/activate", HttpStatusCode.OK, connection));

    public AiConnectionsScenario WithModels(string provider, AiConnectionModelsResponse models) =>
        Script(() => _http.Answer("GET", $"/ai/connections/{provider}/models", HttpStatusCode.OK, models));

    /// <summary>The local state of another tenant is held back until <paramref name="gate"/> completes.</summary>
    public AiConnectionsScenario WithLocalStatusHeld(Guid tenant, Task gate) =>
        Script(() => _http.AnswerAfter("GET", $"/companies/{tenant:D}/ai/local/status", HttpStatusCode.OK, gate, AiTestData.LocalStatus()));

    /// <summary>One external connection, which can be revoked.</summary>
    public AiConnectionsScenario WithRevocableConnection(McpConnectionResponse connection) => Script(() =>
    {
        _http.Answer("GET", "/ai/mcp/connections", HttpStatusCode.OK, AiTestData.Paged(1, connection));
        _http.Answer("DELETE", $"/ai/mcp/connections/{connection.Id:D}", HttpStatusCode.NoContent);
    });

    public async Task<AiConnectionsScenario> ActAsync(Func<AiConnectionsViewModel, Task> action)
    {
        await action(Page);
        return this;
    }

    /// <summary>A loaded page: Anthropic is active with a compatible model, OpenAI has no key.</summary>
    public Task<AiConnectionsScenario> LoadedWithActiveProviderAsync() =>
        WithProviders(AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo())
            .WithConnections(AiTestData.Connection("Anthropic", active: true, tools: true))
            .WithModels("Anthropic", AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible", "Claude petit")))
            .ActAsync(page => page.LoadAsync(AiTestData.Tenant));

    private AiConnectionsScenario Script(Action script)
    {
        script();
        return this;
    }
}
