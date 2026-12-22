using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Chat.DeleteAiConversation;

/// <summary>Deletes one of the caller's conversations and its messages. Transactional.</summary>
public sealed record DeleteAiConversationCommand(Guid TenantId, Guid ConversationId) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(DeleteAiConversationCommand);
}
