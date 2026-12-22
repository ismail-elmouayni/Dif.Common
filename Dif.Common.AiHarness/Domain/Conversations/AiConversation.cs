using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions;
using FluentResults;

namespace Dif.Common.AiHarness.Domain.Conversations;

/// <summary>
/// A conversation of one user in one tenant (aggregate root). It is never shared: every read and write is filtered by its user and its tenant.
/// Messages are append-only and the conversation expires 90 days after creation.
/// </summary>
public sealed class AiConversation : ITenantScoped
{
    public const int RetentionDays = 90;
    public const int MaxUserMessageLength = 4000;

    private readonly List<AiMessage> _messages = [];

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public AiProviderId Provider { get; private set; }

    public string ModelId { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Set by a stop request; checked between the steps of a turn so that another instance also stops it.</summary>
    public DateTimeOffset? StopRequestedAt { get; private set; }

    public IReadOnlyList<AiMessage> Messages => _messages;

    // Parameterless constructor reserved for persistence materialization; use Start.
    private AiConversation()
    {
    }

    public bool StopRequested => StopRequestedAt is not null;

    public static Result<AiConversation> Start(
        Guid id,
        Guid userId,
        Guid tenantId,
        AiProviderId provider,
        string modelId,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return Result.Fail<AiConversation>(AiErrors.InvalidModel());
        }

        return Result.Ok(new AiConversation
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            Provider = provider,
            ModelId = modelId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(RetentionDays),
        });
    }

    public bool IsOwnedBy(Guid userId, Guid tenantId) => UserId == userId && TenantId == tenantId;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Appends a message. A user message must be non-empty and within the length limit.</summary>
    public Result<AiMessage> Append(
        Guid messageId,
        AiMessageKind kind,
        string content,
        DateTimeOffset now,
        string? toolCallId = null,
        Guid? actionId = null,
        string? providerMetadata = null)
    {
        if (kind == AiMessageKind.User)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return Result.Fail<AiMessage>(AiErrors.MessageEmpty());
            }

            if (content.Length > MaxUserMessageLength)
            {
                return Result.Fail<AiMessage>(AiErrors.MessageTooLong(MaxUserMessageLength));
            }
        }

        var message = new AiMessage(messageId, Id, TenantId, kind, content, now, toolCallId, actionId, providerMetadata);
        _messages.Add(message);
        return Result.Ok(message);
    }

    /// <summary>Records a stop request. Idempotent: the first instant is kept.</summary>
    public void RequestStop(DateTimeOffset now) => StopRequestedAt ??= now;

    /// <summary>Clears a stop request at the start of a new turn.</summary>
    public void ClearStop() => StopRequestedAt = null;
}
