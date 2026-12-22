using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Chat.SendAiMessage;

/// <summary>
/// One turn of the assistant in the tenant of the request: appends the user's message, then runs model steps and permitted tool calls until an answer,
/// a limit, a stop, a provider failure or a pending confirmation. Not transactional: each step is saved as it completes.
/// </summary>
public sealed record SendAiMessageCommand(Guid TenantId, Guid ConversationId, string Text) : ICommand
{
    public string CommandType => nameof(SendAiMessageCommand);

    /// <summary>The text is business content sent to a third party: only its length is printed.</summary>
    public override string ToString() =>
        $"SendAiMessageCommand {{ TenantId = {TenantId}, ConversationId = {ConversationId}, Text = <redacted, {Text?.Length ?? 0} chars> }}";
}
