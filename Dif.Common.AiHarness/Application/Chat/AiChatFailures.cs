using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Application.Chat;

/// <summary>Errors of the chat use cases. A conversation of another user or another tenant is reported as not found.</summary>
public static class AiChatFailures
{
    public static NotFoundError TenantNotFound(Guid tenantId) =>
        new(AiServerTexts.Get("Failure.TenantNotFound"), "Tenant", tenantId.ToString());

    public static NotFoundError ConversationNotFound(Guid conversationId) =>
        new(AiServerTexts.Get("Failure.ConversationNotFound"), "AiConversation", conversationId.ToString());

    public static ConflictError Conflict(string message) => new(message, resourceId: null);

    public static ValidationError Invalid(string message, string propertyName) => new(message, propertyName);
}
