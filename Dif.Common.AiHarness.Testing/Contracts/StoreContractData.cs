using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Testing.Contracts;

/// <summary>Builds valid aggregates for the storage contract tests. Every value is fixed except the identifiers the caller passes.</summary>
public static class StoreContractData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public static AiProviderConnection Connection(Guid userId, AiProviderId provider) =>
        AiProviderConnection.Create(Guid.NewGuid(), userId, provider, "ciphertext", "1234", "model-a", null).Value;

    public static AiConversation Conversation(Guid userId, Guid tenantId) =>
        AiConversation.Start(Guid.NewGuid(), userId, tenantId, AiProviderId.Anthropic, "model-a", Now).Value;

    public static AiActionRecord ProposedAction(Guid userId, Guid tenantId, Guid conversationId) =>
        AiActionRecord.Propose(
            Guid.NewGuid(),
            conversationId,
            userId,
            tenantId,
            AiProviderId.Anthropic,
            "model-a",
            "rename_item",
            AiEffectLevel.Validate,
            "{}",
            "Rename the item",
            "hash-1",
            AiPolicyDecision.RequireConfirmation,
            Guid.NewGuid(),
            Now);

    /// <summary>An action waiting for the user (awaiting confirmation, not expired): the state the pending list and the decision work on.</summary>
    public static AiActionRecord Action(Guid userId, Guid tenantId, Guid conversationId)
    {
        var action = ProposedAction(userId, tenantId, conversationId);
        var requested = action.RequestConfirmation("state-hash-1", "{}", Now.AddMinutes(30));
        return requested.IsFailed ? throw new InvalidOperationException("The contract data is not a valid action.") : action;
    }

    public static TenantAiPolicy Policy(Guid tenantId)
    {
        var policy = TenantAiPolicy.Create(tenantId);
        policy.SetEnabled(true);
        return policy;
    }

    public static AiMcpConnection McpConnection(Guid userId, Guid tenantId, string clientId) =>
        AiMcpConnection.Grant(Guid.NewGuid(), userId, tenantId, clientId, "Client", ["mcp:read"], Guid.NewGuid().ToString("N"), Now).Value;
}
