using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>One tool call requested by the model in a turn. The tenant is not here: it is the established tenant of the request.</summary>
public sealed record AiToolInvocation(
    Guid UserId,
    Guid ConversationId,
    AiProviderId Provider,
    string ModelId,
    string ToolCallId,
    string CapabilityName,
    string ArgumentsJson,
    int CallsBeforeThisOne,
    string? DeclaredClientName = null)
{
    /// <summary>The web search of the turn; null when the provider has none and on the external channel.</summary>
    public AiTurnWebSearch? WebSearch { get; init; }
}
