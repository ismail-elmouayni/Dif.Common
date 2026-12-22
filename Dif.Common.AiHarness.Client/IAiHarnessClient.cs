using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Client;

/// <summary>
/// The typed client of the harness API (the routes of <c>MapAiHarness</c>). Personal routes (providers, connections, the caller's MCP connections)
/// take no tenant; tenant routes take the tenant identifier, which the host supplies from its own context. Every call returns an
/// <see cref="AiApiResult{T}"/>: no exception for an HTTP failure, and <see cref="AiApiResult.IsUnreachable"/> when no answer came.
/// </summary>
public interface IAiHarnessClient
{
    // ---- Providers and connections (personal) ----

    /// <summary>Onboarding metadata of each provider (<c>GET /ai/providers</c>).</summary>
    Task<AiApiResult<IReadOnlyList<AiProviderOnboardingResponse>>> ListProvidersAsync(CancellationToken ct = default);

    /// <summary>The optional catalog labels of the models (<c>GET /ai/models</c>).</summary>
    Task<AiApiResult<IReadOnlyList<AiModelResponse>>> ListModelsAsync(CancellationToken ct = default);

    /// <summary>The caller's connections, one per provider, with the key hint only (<c>GET /ai/connections</c>).</summary>
    Task<AiApiResult<IReadOnlyList<AiConnectionResponse>>> ListConnectionsAsync(CancellationToken ct = default);

    /// <summary>Saves the caller's key for a provider (<c>PUT /ai/connections/{provider}</c>). The key is write-only.</summary>
    Task<AiApiResult<AiConnectionResponse>> SaveConnectionAsync(string provider, SaveAiConnectionRequest request, CancellationToken ct = default);

    /// <summary>The cached model list of the caller's connection, with each model's compatibility (<c>GET /ai/connections/{provider}/models</c>).</summary>
    Task<AiApiResult<AiConnectionModelsResponse>> GetConnectionModelsAsync(string provider, CancellationToken ct = default);

    /// <summary>Reads the model list again with the stored key (<c>POST /ai/connections/{provider}/models/refresh</c>).</summary>
    Task<AiApiResult<AiConnectionModelsResponse>> RefreshConnectionModelsAsync(string provider, CancellationToken ct = default);

    /// <summary>Tests one model, or the selected one when <paramref name="modelId"/> is null (<c>POST /ai/connections/{provider}/test</c>).</summary>
    Task<AiApiResult<AiConnectionTestResponse>> TestConnectionAsync(string provider, string? modelId = null, CancellationToken ct = default);

    /// <summary>Makes the connection the active one (<c>POST /ai/connections/{provider}/activate</c>).</summary>
    Task<AiApiResult<AiConnectionResponse>> ActivateConnectionAsync(string provider, CancellationToken ct = default);

    /// <summary>Deletes the caller's key for a provider (<c>DELETE /ai/connections/{provider}</c>).</summary>
    Task<AiApiResult> DeleteConnectionAsync(string provider, CancellationToken ct = default);

    // ---- Tenant policy and status ----

    /// <summary>The tenant AI state for the caller (<c>GET /{tenant}/ai/status</c>).</summary>
    Task<AiApiResult<AiTenantStatusResponse>> GetTenantStatusAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>The tenant AI policy, for its administrator (<c>GET /{tenant}/ai/policy</c>).</summary>
    Task<AiApiResult<AiPolicyResponse>> GetPolicyAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Replaces the tenant AI policy (<c>PUT /{tenant}/ai/policy</c>).</summary>
    Task<AiApiResult<AiPolicyResponse>> UpdatePolicyAsync(Guid tenantId, UpdateAiPolicyRequest request, CancellationToken ct = default);

    /// <summary>Suspends the AI at once for the tenant (<c>POST /{tenant}/ai/policy/suspend</c>).</summary>
    Task<AiApiResult<AiPolicyResponse>> SuspendPolicyAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Resumes a suspended AI (<c>POST /{tenant}/ai/policy/resume</c>).</summary>
    Task<AiApiResult<AiPolicyResponse>> ResumePolicyAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>The local assistant's state for the tenant (<c>GET /{tenant}/ai/local/status</c>).</summary>
    Task<AiApiResult<LocalAiStatusResponse>> GetLocalStatusAsync(Guid tenantId, CancellationToken ct = default);

    // ---- Conversations and turns ----

    /// <summary>The caller's conversations in the tenant, paged (<c>GET /{tenant}/ai/conversations</c>).</summary>
    Task<AiApiResult<AiPagedResponse<AiConversationResponse>>> ListConversationsAsync(Guid tenantId, int page = 1, int pageSize = 20, CancellationToken ct = default);

    /// <summary>Starts a conversation; a null provider uses the caller's active connection (<c>POST /{tenant}/ai/conversations</c>).</summary>
    Task<AiApiResult<AiConversationResponse>> StartConversationAsync(Guid tenantId, string? provider = null, CancellationToken ct = default);

    /// <summary>Deletes a conversation and its messages (<c>DELETE /{tenant}/ai/conversations/{id}</c>).</summary>
    Task<AiApiResult> DeleteConversationAsync(Guid tenantId, Guid conversationId, CancellationToken ct = default);

    /// <summary>
    /// The messages of a conversation, paged (<c>GET .../conversations/{id}/messages</c>). <paramref name="after"/> keeps only the messages created
    /// later than that instant (<c>?after=</c>), for polling while a turn runs.
    /// </summary>
    Task<AiApiResult<AiPagedResponse<AiMessageResponse>>> ListMessagesAsync(
        Guid tenantId,
        Guid conversationId,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default,
        DateTimeOffset? after = null);

    /// <summary>Sends a user message and runs one turn (<c>POST .../conversations/{id}/messages</c>). The client waits up to the turn timeout.</summary>
    Task<AiApiResult<AiTurnResponse>> SendMessageAsync(Guid tenantId, Guid conversationId, string text, CancellationToken ct = default);

    /// <summary>Asks the running turn of a conversation to stop (<c>POST .../conversations/{id}/stop</c>).</summary>
    Task<AiApiResult> StopTurnAsync(Guid tenantId, Guid conversationId, CancellationToken ct = default);

    // ---- Actions ----

    /// <summary>The AI action log of the tenant, paged, with optional filters (<c>GET /{tenant}/ai/actions</c>).</summary>
    Task<AiApiResult<AiPagedResponse<AiActionAuditResponse>>> ListActionsAsync(
        Guid tenantId,
        int page = 1,
        int pageSize = 20,
        Guid? userId = null,
        string? status = null,
        string? accessMode = null,
        bool withFindings = false,
        CancellationToken ct = default);

    /// <summary>The caller's actions awaiting a confirmation in the tenant (<c>GET /{tenant}/ai/actions/pending</c>).</summary>
    Task<AiApiResult<PendingAiActionsResponse>> ListPendingActionsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>One action with its real state (<c>GET /{tenant}/ai/actions/{id}</c>).</summary>
    Task<AiApiResult<AiActionResponse>> GetActionAsync(Guid tenantId, Guid actionId, CancellationToken ct = default);

    /// <summary>The human decision on a pending action (<c>POST .../actions/{id}/decision</c>).</summary>
    Task<AiApiResult<AiActionResponse>> DecideActionAsync(Guid tenantId, Guid actionId, DecideAiActionRequest request, CancellationToken ct = default);

    /// <summary>Re-checks a pending action against its target state (<c>POST .../actions/{id}/recheck</c>).</summary>
    Task<AiApiResult<AiActionResponse>> RecheckActionAsync(Guid tenantId, Guid actionId, CancellationToken ct = default);

    // ---- External MCP connections ----

    /// <summary>Public information of the external MCP server (<c>GET /ai/mcp/info</c>). No secret.</summary>
    Task<AiApiResult<McpServerInfoResponse>> GetMcpServerInfoAsync(CancellationToken ct = default);

    /// <summary>The caller's external MCP connections, paged. Never a token (<c>GET /ai/mcp/connections</c>).</summary>
    Task<AiApiResult<AiPagedResponse<McpConnectionResponse>>> ListMcpConnectionsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default);

    /// <summary>Revokes one of the caller's external MCP connections (<c>DELETE /ai/mcp/connections/{id}</c>).</summary>
    Task<AiApiResult> RevokeMcpConnectionAsync(Guid connectionId, CancellationToken ct = default);

    /// <summary>The external MCP connections of the tenant, read-only for its administrator (<c>GET /{tenant}/ai/mcp/connections</c>).</summary>
    Task<AiApiResult<AiPagedResponse<McpConnectionResponse>>> ListTenantMcpConnectionsAsync(Guid tenantId, int page = 1, int pageSize = 50, CancellationToken ct = default);
}
