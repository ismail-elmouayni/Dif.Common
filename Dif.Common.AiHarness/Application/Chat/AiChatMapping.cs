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
        new(message.Id, message.ConversationId, KindName(message.Kind), message.Content, message.ToolCallId, message.ActionId, message.CreatedAt);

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
