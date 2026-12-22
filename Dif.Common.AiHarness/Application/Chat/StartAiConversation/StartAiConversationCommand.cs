using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Chat.StartAiConversation;

/// <summary>
/// Starts a conversation in the tenant established for the request. A keyed provider uses the caller's active, verified connection (or the one named
/// by the request). A platform-managed provider needs no connection: it requires the local assistant to be offered and usable, and freezes the model
/// reference. Transactional.
/// </summary>
public sealed record StartAiConversationCommand(Guid TenantId, string? Provider = null) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(StartAiConversationCommand);
}
