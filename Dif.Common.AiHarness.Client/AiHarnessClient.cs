using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Dif.Common.AiHarness.Client.Http;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Client;

/// <summary>
/// The HTTP implementation of <see cref="IAiHarnessClient"/> over the routes of <c>MapAiHarness</c>. The <see cref="HttpClient"/> comes from the host
/// (its authenticated API client): this class adds no credential and no base address of its own.
/// </summary>
public sealed class AiHarnessClient : IAiHarnessClient
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly AiHarnessClientOptions _options;

    public AiHarnessClient(HttpClient http, AiHarnessClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        _http = http;
        _options = options;
    }

    // ---- Providers and connections ----

    public Task<AiApiResult<IReadOnlyList<AiProviderOnboardingResponse>>> ListProvidersAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AiProviderOnboardingResponse>>("/ai/providers", ct);

    public Task<AiApiResult<IReadOnlyList<AiModelResponse>>> ListModelsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AiModelResponse>>("/ai/models", ct);

    public Task<AiApiResult<IReadOnlyList<AiConnectionResponse>>> ListConnectionsAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AiConnectionResponse>>("/ai/connections", ct);

    public Task<AiApiResult<AiConnectionResponse>> SaveConnectionAsync(string provider, SaveAiConnectionRequest request, CancellationToken ct = default) =>
        SendAsync<AiConnectionResponse>(HttpMethod.Put, ConnectionUrl(provider), JsonContent.Create(request, options: _json), ct);

    public Task<AiApiResult<AiConnectionModelsResponse>> GetConnectionModelsAsync(string provider, CancellationToken ct = default) =>
        GetAsync<AiConnectionModelsResponse>($"{ConnectionUrl(provider)}/models", ct);

    public Task<AiApiResult<AiConnectionModelsResponse>> RefreshConnectionModelsAsync(string provider, CancellationToken ct = default) =>
        SendAsync<AiConnectionModelsResponse>(HttpMethod.Post, $"{ConnectionUrl(provider)}/models/refresh", content: null, ct);

    public Task<AiApiResult<AiConnectionTestResponse>> TestConnectionAsync(string provider, string? modelId = null, CancellationToken ct = default) =>
        SendAsync<AiConnectionTestResponse>(HttpMethod.Post, $"{ConnectionUrl(provider)}/test{Query(("modelId", modelId))}", content: null, ct);

    public Task<AiApiResult<AiConnectionResponse>> ActivateConnectionAsync(string provider, CancellationToken ct = default) =>
        SendAsync<AiConnectionResponse>(HttpMethod.Post, $"{ConnectionUrl(provider)}/activate", content: null, ct);

    public Task<AiApiResult> DeleteConnectionAsync(string provider, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, ConnectionUrl(provider), content: null, ct);

    // ---- Tenant policy and status ----

    public Task<AiApiResult<AiTenantStatusResponse>> GetTenantStatusAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<AiTenantStatusResponse>($"{Tenant(tenantId)}/status", ct);

    public Task<AiApiResult<AiPolicyResponse>> GetPolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<AiPolicyResponse>($"{Tenant(tenantId)}/policy", ct);

    public Task<AiApiResult<AiPolicyResponse>> UpdatePolicyAsync(Guid tenantId, UpdateAiPolicyRequest request, CancellationToken ct = default) =>
        SendAsync<AiPolicyResponse>(HttpMethod.Put, $"{Tenant(tenantId)}/policy", JsonContent.Create(request, options: _json), ct);

    public Task<AiApiResult<AiPolicyResponse>> SuspendPolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        SendAsync<AiPolicyResponse>(HttpMethod.Post, $"{Tenant(tenantId)}/policy/suspend", content: null, ct);

    public Task<AiApiResult<AiPolicyResponse>> ResumePolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        SendAsync<AiPolicyResponse>(HttpMethod.Post, $"{Tenant(tenantId)}/policy/resume", content: null, ct);

    public Task<AiApiResult<LocalAiStatusResponse>> GetLocalStatusAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<LocalAiStatusResponse>($"{Tenant(tenantId)}/local/status", ct);

    // ---- Conversations and turns ----

    public Task<AiApiResult<AiPagedResponse<AiConversationResponse>>> ListConversationsAsync(
        Guid tenantId,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default) =>
        GetAsync<AiPagedResponse<AiConversationResponse>>($"{Tenant(tenantId)}/conversations{Paging(page, pageSize)}", ct);

    public Task<AiApiResult<AiConversationResponse>> StartConversationAsync(Guid tenantId, string? provider = null, CancellationToken ct = default)
    {
        var content = provider is null ? null : JsonContent.Create(new StartAiConversationRequest(provider), options: _json);
        return SendAsync<AiConversationResponse>(HttpMethod.Post, $"{Tenant(tenantId)}/conversations", content, ct);
    }

    public Task<AiApiResult> DeleteConversationAsync(Guid tenantId, Guid conversationId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, ConversationUrl(tenantId, conversationId), content: null, ct);

    public Task<AiApiResult<AiPagedResponse<AiMessageResponse>>> ListMessagesAsync(
        Guid tenantId,
        Guid conversationId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default,
        DateTimeOffset? after = null) =>
        GetAsync<AiPagedResponse<AiMessageResponse>>($"{ConversationUrl(tenantId, conversationId)}/messages{MessagesQuery(page, pageSize, after)}", ct);

    public Task<AiApiResult<AiTurnResponse>> SendMessageAsync(Guid tenantId, Guid conversationId, string text, CancellationToken ct = default) =>
        SendAsync<AiTurnResponse>(
            HttpMethod.Post,
            $"{ConversationUrl(tenantId, conversationId)}/messages",
            JsonContent.Create(new SendAiMessageRequest(text), options: _json),
            ct,
            _options.TurnTimeout);

    public Task<AiApiResult> StopTurnAsync(Guid tenantId, Guid conversationId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, $"{ConversationUrl(tenantId, conversationId)}/stop", content: null, ct);

    // ---- Actions ----

    public Task<AiApiResult<AiPagedResponse<AiActionAuditResponse>>> ListActionsAsync(
        Guid tenantId,
        int page = 1,
        int pageSize = 20,
        Guid? userId = null,
        string? status = null,
        string? accessMode = null,
        bool withFindings = false,
        CancellationToken ct = default)
    {
        var query = Query(
            ("page", page.ToString(CultureInfo.InvariantCulture)),
            ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)),
            ("userId", userId?.ToString("D")),
            ("status", status),
            ("accessMode", accessMode),
            ("withFindings", withFindings ? "true" : null));
        return GetAsync<AiPagedResponse<AiActionAuditResponse>>($"{Tenant(tenantId)}/actions{query}", ct);
    }

    public Task<AiApiResult<PendingAiActionsResponse>> ListPendingActionsAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<PendingAiActionsResponse>($"{Tenant(tenantId)}/actions/pending", ct);

    public Task<AiApiResult<AiActionResponse>> GetActionAsync(Guid tenantId, Guid actionId, CancellationToken ct = default) =>
        GetAsync<AiActionResponse>(ActionUrl(tenantId, actionId), ct);

    public Task<AiApiResult<AiActionResponse>> DecideActionAsync(Guid tenantId, Guid actionId, DecideAiActionRequest request, CancellationToken ct = default) =>
        SendAsync<AiActionResponse>(HttpMethod.Post, $"{ActionUrl(tenantId, actionId)}/decision", JsonContent.Create(request, options: _json), ct);

    public Task<AiApiResult<AiActionResponse>> RecheckActionAsync(Guid tenantId, Guid actionId, CancellationToken ct = default) =>
        SendAsync<AiActionResponse>(HttpMethod.Post, $"{ActionUrl(tenantId, actionId)}/recheck", content: null, ct);

    // ---- External MCP connections ----

    public Task<AiApiResult<McpServerInfoResponse>> GetMcpServerInfoAsync(CancellationToken ct = default) =>
        GetAsync<McpServerInfoResponse>("/ai/mcp/info", ct);

    public Task<AiApiResult<AiPagedResponse<McpConnectionResponse>>> ListMcpConnectionsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        GetAsync<AiPagedResponse<McpConnectionResponse>>($"/ai/mcp/connections{Paging(page, pageSize)}", ct);

    public Task<AiApiResult> RevokeMcpConnectionAsync(Guid connectionId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"/ai/mcp/connections/{connectionId:D}", content: null, ct);

    public Task<AiApiResult<AiPagedResponse<McpConnectionResponse>>> ListTenantMcpConnectionsAsync(
        Guid tenantId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default) =>
        GetAsync<AiPagedResponse<McpConnectionResponse>>($"{Tenant(tenantId)}/mcp/connections{Paging(page, pageSize)}", ct);

    // ---- Route helpers ----

    private string Tenant(Guid tenantId) => $"/{_options.TenantSegment}/{tenantId:D}/ai";

    private string ConversationUrl(Guid tenantId, Guid conversationId) => $"{Tenant(tenantId)}/conversations/{conversationId:D}";

    private string ActionUrl(Guid tenantId, Guid actionId) => $"{Tenant(tenantId)}/actions/{actionId:D}";

    private static string ConnectionUrl(string provider) => $"/ai/connections/{Uri.EscapeDataString(provider)}";

    /// <summary>The paging of a message list, plus <c>after</c> (ISO 8601, "O") when the caller polls for the newer messages only.</summary>
    private static string MessagesQuery(int page, int pageSize, DateTimeOffset? after) =>
        Query(
            ("page", page.ToString(CultureInfo.InvariantCulture)),
            ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)),
            ("after", after?.ToString("O", CultureInfo.InvariantCulture)));

    private static string Paging(int page, int pageSize) =>
        Query(("page", page.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The query string of the parameters that have a value; none when all are null.</summary>
    private static string Query(params (string Name, string? Value)[] parameters)
    {
        var parts = parameters
            .Where(parameter => parameter.Value is not null)
            .Select(parameter => $"{parameter.Name}={Uri.EscapeDataString(parameter.Value!)}")
            .ToArray();
        return parts.Length == 0 ? string.Empty : "?" + string.Join('&', parts);
    }

    // ---- Transport ----

    private Task<AiApiResult<T>> GetAsync<T>(string url, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, url, content: null, ct);

    /// <summary>
    /// Sends one request and reads the answer. An HTTP failure is a result, never an exception. No answer (network failure, or the client's own
    /// timeout while the caller did not cancel) is an <see cref="AiApiErrorCodes.Unreachable"/> result.
    /// </summary>
    private async Task<AiApiResult<T>> SendAsync<T>(HttpMethod method, string url, HttpContent? content, CancellationToken ct, TimeSpan? timeout = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (timeout is { } limit)
        {
            deadline.CancelAfter(limit);
        }

        try
        {
            using var request = new HttpRequestMessage(method, url) { Content = content };
            using var response = await _http.SendAsync(request, deadline.Token);
            if (response.IsSuccessStatusCode)
            {
                var value = await response.Content.ReadFromJsonAsync<T>(_json, deadline.Token);
                return new AiApiResult<T>(response.StatusCode, value, null, AiHttpFailures.NoFieldErrors);
            }

            var failure = await AiHttpFailures.ReadAsync(response, deadline.Token);
            return new AiApiResult<T>(response.StatusCode, default, failure.Message, failure.FieldErrors, failure.Code);
        }
        catch (HttpRequestException)
        {
            return AiHttpFailures.Unreachable<T>();
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return AiHttpFailures.Unreachable<T>();
        }
    }

    /// <summary>The variant without payload: a 204 or any success body is ignored.</summary>
    private async Task<AiApiResult> SendAsync(HttpMethod method, string url, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        try
        {
            using var response = await _http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                return new AiApiResult(response.StatusCode, null, AiHttpFailures.NoFieldErrors);
            }

            var failure = await AiHttpFailures.ReadAsync(response, ct);
            return new AiApiResult(response.StatusCode, failure.Message, failure.FieldErrors, failure.Code);
        }
        catch (HttpRequestException)
        {
            return AiHttpFailures.Unreachable();
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return AiHttpFailures.Unreachable();
        }
    }
}
