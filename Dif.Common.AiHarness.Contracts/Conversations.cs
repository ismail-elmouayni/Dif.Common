namespace Dif.Common.AiHarness.Contracts;

/// <summary>A conversation of the caller in one tenant. Provider and model are frozen at creation.</summary>
public sealed record AiConversationResponse(
    Guid Id,
    Guid TenantId,
    string Provider,
    string ModelId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);

/// <summary>
/// One message of a conversation. <see cref="Kind"/> is an <see cref="AiNames.MessageKinds"/> value. <see cref="Content"/> for a tool result is
/// the untrusted-data envelope, never an instruction to the user.
/// </summary>
public sealed record AiMessageResponse(
    Guid Id,
    Guid ConversationId,
    string Kind,
    string Content,
    string? ToolCallId,
    Guid? ActionId,
    DateTimeOffset CreatedAt)
{
    /// <summary>The web pages of a web search result, to show as links with the answer of the turn. Null for every other message.</summary>
    public IReadOnlyList<AiWebSource>? Sources { get; init; }
}

/// <summary>Result of one turn: the messages it appended and its state (<see cref="AiNames.TurnStates"/>). <see cref="Notice"/> explains a limit or a failure.</summary>
public sealed record AiTurnResponse(IReadOnlyList<AiMessageResponse> Messages, string TurnState, string? Notice);

/// <summary>A user message sent to the assistant. The text is limited to 4000 characters.</summary>
public sealed record SendAiMessageRequest(string Text)
{
    /// <summary>The text is not printed, only its length.</summary>
    public override string ToString() => $"SendAiMessageRequest {{ Text = <redacted, {Text?.Length ?? 0} chars> }}";
}

/// <summary>Optional body of the conversation start. A null provider uses the caller's active keyed connection.</summary>
public sealed record StartAiConversationRequest(string? Provider);
