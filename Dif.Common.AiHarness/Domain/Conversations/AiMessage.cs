using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Domain.Conversations;

/// <summary>An append-only message of a conversation. Created only through <see cref="AiConversation.Append"/>.</summary>
public sealed class AiMessage : ITenantScoped
{
    internal AiMessage(
        Guid id,
        Guid conversationId,
        Guid tenantId,
        AiMessageKind kind,
        string content,
        DateTimeOffset createdAt,
        string? toolCallId,
        Guid? actionId,
        string? providerMetadata)
    {
        Id = id;
        ConversationId = conversationId;
        TenantId = tenantId;
        Kind = kind;
        Content = content;
        CreatedAt = createdAt;
        ToolCallId = toolCallId;
        ActionId = actionId;
        ProviderMetadata = providerMetadata;
    }

    // Parameterless constructor reserved for persistence materialization.
    private AiMessage()
    {
    }

    public Guid Id { get; private set; }

    public Guid ConversationId { get; private set; }

    public Guid TenantId { get; private set; }

    public AiMessageKind Kind { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? ToolCallId { get; private set; }

    public Guid? ActionId { get; private set; }

    /// <summary>Provider data replayed with a tool call (thought signature, reasoning items). Never shown to the user and never sent to another provider.</summary>
    public string? ProviderMetadata { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
