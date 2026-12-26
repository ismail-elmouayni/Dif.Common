using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// What a tool session is bound to for one turn: the user, the tenant, the conversation, the frozen provider and model, the instant after which no
/// call is served, and the tenant policy the tool list is computed from. Nothing here comes from the model.
/// </summary>
public sealed record AiTurnContext(
    Guid UserId,
    Guid TenantId,
    Guid ConversationId,
    AiProviderId Provider,
    string ModelId,
    DateTimeOffset ExpiresAt,
    TenantAiPolicy Policy)
{
    /// <summary>The web search of the turn; null when the provider has none.</summary>
    public AiTurnWebSearch? WebSearch { get; init; }
}
