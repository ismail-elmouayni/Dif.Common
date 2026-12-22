using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Chat.StopAiTurn;

public sealed class StopAiTurnCommandHandler(
    IAiHostContext host,
    IAiConversationStore conversations,
    AiTurnRegistry turns,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<StopAiTurnCommand>
{
    public async Task<Result> HandleAsync(StopAiTurnCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail(AiChatFailures.TenantNotFound(command.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var conversation = await conversations.FindAsync(command.ConversationId, userId, command.TenantId, cancellationToken);
        if (conversation is null)
        {
            return Result.Fail(AiChatFailures.ConversationNotFound(command.ConversationId));
        }

        conversation.RequestStop(clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        turns.Cancel(conversation.Id);
        return Result.Ok();
    }
}
