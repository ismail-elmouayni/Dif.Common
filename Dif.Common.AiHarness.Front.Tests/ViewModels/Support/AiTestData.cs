using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

/// <summary>The contract records the ViewModel tests build, with the defaults a server answer would carry.</summary>
public static class AiTestData
{
    public static readonly Guid Tenant = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f40");

    public static readonly Guid OtherTenant = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f41");

    public static readonly Guid ConversationId = new("0b1f7c2e-3d4a-4e5f-8a9b-1c2d3e4f5a6b");

    public static readonly Guid OtherConversationId = new("0b1f7c2e-3d4a-4e5f-8a9b-1c2d3e4f5a6c");

    public static readonly Guid ActionId = new("9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d");

    public static readonly Guid ConnectionId = new("11111111-2222-4333-8444-555555555555");

    public static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The path of a tenant route (<c>MapAiHarness</c> with the default <c>companies</c> segment).</summary>
    public static string TenantPath(string suffix = "") => $"/companies/{Tenant:D}/ai{suffix}";

    public static AiProviderOnboardingResponse AnthropicInfo() =>
        new("Anthropic", "Claude", "https://keys.test/anthropic", "sk-ant-", "Facturation à l'usage.");

    public static AiProviderOnboardingResponse OpenAiInfo() =>
        new("OpenAI", "OpenAI", "https://keys.test/openai", "sk-", "Facturation à l'usage.");

    public static AiConnectionResponse Connection(
        string provider = "Anthropic",
        string status = "Connected",
        bool active = false,
        bool consented = true,
        string keyHint = "1234",
        string modelId = "claude-small",
        bool? tools = null) =>
        new(provider, keyHint, modelId, status, active, tools, consented ? Now : null, null, null, 0);

    public static AiConnectionModelResponse Model(string id, string compatibility, string? name = null) =>
        new(id, name ?? id, compatibility, null);

    public static AiConnectionModelsResponse Models(string provider, string selectedModelId, params AiConnectionModelResponse[] models) =>
        new(provider, selectedModelId, Now, models);

    public static AiConnectionTestResponse TestResult(string compatibility, string message = "Réponse reçue.", string status = "Connected") =>
        new(status, message, "claude-small", compatibility);

    public static AiConversationResponse Conversation(Guid id, string provider = "Anthropic") =>
        new(id, Tenant, provider, "claude-small", Now, Now.AddDays(1));

    public static AiMessageResponse Message(Guid id, Guid conversationId, string kind = "assistant", string content = "Réponse", int minute = 0) =>
        new(id, conversationId, kind, content, null, null, Now.AddMinutes(minute));

    public static AiTurnResponse Turn(string turnState = "completed", string? notice = null, params AiMessageResponse[] messages) =>
        new(messages, turnState, notice);

    public static AiTenantStatusResponse TenantStatus(bool enabled = true, bool suspended = false, params string[] providers) =>
        new(enabled, suspended, providers, [], false);

    public static LocalAiStatusResponse LocalStatus(string state = "Ready", bool offered = true, bool provisional = false, bool evaluation = false) =>
        new(offered, state, string.Empty, true, true, "local-model", "1.0", null, null, provisional, evaluation, true, Now);

    public static AiActionResponse Action(string status = "AwaitingConfirmation", bool requiresAttestation = true, string? reason = null) =>
        new(ActionId, ConversationId, "get_company", "Transmit", "RequireConfirmation", status, reason, null, [], [], [], requiresAttestation, Now.AddHours(1), Now);

    public static PendingAiActionDto PendingAction(Guid id, Guid? target = null, int minute = 0) =>
        new(id, "get_company", target, Now.AddMinutes(minute), Now.AddHours(1), [], []);

    public static McpConnectionResponse McpConnection(string name, string state = "Connected", params string[] scopes) =>
        new(Guid.NewGuid(), name, Tenant, "Organisation", Now, null, Now.AddDays(30), scopes.Length == 0 ? ["mcp:read"] : scopes, state, null);

    public static McpConnectionResponse McpConnectionUsedAt(DateTimeOffset? lastUsedAt) =>
        McpConnection("Claude") with { LastUsedAt = lastUsedAt };

    public static AiPolicyRuleDto Rule(string family, string level, string decision) => new(family, level, decision);

    public static AiPolicyResponse Policy(bool enabled, DateTimeOffset? suspendedAt, IReadOnlyList<string> providers, params AiPolicyRuleDto[] rules) =>
        new(enabled, suspendedAt, providers, rules, false);

    public static AiPagedResponse<T> Paged<T>(int totalCount, params T[] items) => new(items, totalCount, 1, 20);
}
