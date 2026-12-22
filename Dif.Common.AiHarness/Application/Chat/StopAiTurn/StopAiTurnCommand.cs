using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Chat.StopAiTurn;

/// <summary>Asks the running turn of a conversation to stop. The stop instant is stored, so that a turn on another instance sees it too.</summary>
public sealed record StopAiTurnCommand(Guid TenantId, Guid ConversationId) : ICommand
{
    public string CommandType => nameof(StopAiTurnCommand);
}
