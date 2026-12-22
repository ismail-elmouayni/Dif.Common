using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Conversations;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.StartAiConversation;

public sealed class StartAiConversationCommandHandler(
    IAiHostContext host,
    AiProviderCatalog providers,
    IAiConnectionStore connections,
    IAiConversationStore conversations,
    TimeProvider clock,
    LocalAiModelOptions? local = null) : ICommandHandler<StartAiConversationCommand, AiConversationResponse>
{
    public async Task<Result<AiConversationResponse>> HandleAsync(StartAiConversationCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiConversationResponse>(AiChatFailures.TenantNotFound(command.TenantId));
        }

        AiProviderId? requested = null;
        if (command.Provider is not null)
        {
            if (!AiProviderId.TryParse(command.Provider, out var parsed) || !providers.TryGet(parsed, out _))
            {
                return Result.Fail<AiConversationResponse>(AiChatFailures.Invalid(AiChatNotices.UnknownProvider, nameof(command.Provider)));
            }

            requested = parsed;
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        if (requested is { } provider && providers.AuthModeOf(provider) == AiProviderAuthMode.PlatformManaged)
        {
            return StartPlatform(provider, userId, command.TenantId);
        }

        var active = (await connections.ListAsync(userId, cancellationToken))
            .FirstOrDefault(connection => connection.IsActive && connection.IsUsable && (requested is null || connection.Provider.Equals(requested.Value)));
        if (active is null)
        {
            return Result.Fail<AiConversationResponse>(AiChatFailures.Conflict(AiChatNotices.ConnectionUnusable));
        }

        return Start(Guid.NewGuid(), userId, command.TenantId, active.Provider, active.SelectedModelId);
    }

    private Result<AiConversationResponse> StartPlatform(AiProviderId provider, Guid userId, Guid tenantId)
    {
        var options = local ?? new LocalAiModelOptions();
        if (!options.Offered)
        {
            return Result.Fail<AiConversationResponse>(AiChatFailures.Conflict(AiChatNotices.LocalNotOffered));
        }

        if (!options.CanStartConversation)
        {
            return Result.Fail<AiConversationResponse>(AiChatFailures.Conflict(AiChatNotices.LocalNotValidated));
        }

        var reference = options.ModelRef;
        if (reference.IsFailed)
        {
            return Result.Fail<AiConversationResponse>(AiChatFailures.Conflict(AiChatNotices.LocalConfigurationInvalid));
        }

        return Start(Guid.NewGuid(), userId, tenantId, provider, reference.Value.ToString());
    }

    private Result<AiConversationResponse> Start(Guid id, Guid userId, Guid tenantId, AiProviderId provider, string modelId)
    {
        var started = AiConversation.Start(id, userId, tenantId, provider, modelId, clock.GetUtcNow());
        if (started.IsFailed)
        {
            return Result.Fail<AiConversationResponse>(started.Errors);
        }

        conversations.Add(started.Value);
        return Result.Ok(AiChatMapping.ToResponse(started.Value));
    }
}
