using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.DeleteAiConversation;

public sealed class DeleteAiConversationCommandHandler(IAiHostContext host, IAiConversationStore conversations)
    : ICommandHandler<DeleteAiConversationCommand>
{
    public async Task<Result> HandleAsync(DeleteAiConversationCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail(AiChatFailures.TenantNotFound(command.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var owned = await conversations.FindAsync(command.ConversationId, userId, command.TenantId, cancellationToken);
        if (owned is null)
        {
            return Result.Fail(AiChatFailures.ConversationNotFound(command.ConversationId));
        }

        conversations.Remove(owned);
        return Result.Ok();
    }
}
