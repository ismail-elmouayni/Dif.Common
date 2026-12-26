using System.Text.Json;
using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Application.Chat;

/// <summary>Maps conversations and messages to their Contracts. Provider and model are frozen on the conversation.</summary>
public static class AiChatMapping
{
    public static AiConversationResponse ToResponse(AiConversation conversation) =>
        new(conversation.Id, conversation.TenantId, conversation.Provider.Value, conversation.ModelId, conversation.CreatedAt, conversation.ExpiresAt);

    public static AiMessageResponse ToResponse(AiMessage message) =>
        new(message.Id, message.ConversationId, KindName(message.Kind), message.Content, message.ToolCallId, message.ActionId, message.CreatedAt)
        {
            Sources = message.Kind == AiMessageKind.ToolResult ? SourcesOf(message.Content) : null,
        };

    /// <summary>The sources of a stored web search result. Only an envelope that the harness flagged is read.</summary>
    private static List<AiWebSource>? SourcesOf(string envelope)
    {
        try
        {
            return JsonNode.Parse(envelope) is JsonObject node && node[AiWebSearchContent.EnvelopeField] is JsonValue flag && flag.TryGetValue<bool>(out var search) && search
                ? node["data"]?["sources"].Deserialize<List<AiWebSource>>(AiJson.Options)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string KindName(AiMessageKind kind) => kind switch
    {
        AiMessageKind.User => AiNames.MessageKinds.User,
        AiMessageKind.Assistant => AiNames.MessageKinds.Assistant,
        AiMessageKind.ToolCall => AiNames.MessageKinds.ToolCall,
        AiMessageKind.ToolResult => AiNames.MessageKinds.ToolResult,
        AiMessageKind.Confirmation => AiNames.MessageKinds.Confirmation,
        AiMessageKind.Proposal => AiNames.MessageKinds.Proposal,
        _ => AiNames.MessageKinds.Notice,
    };
}
