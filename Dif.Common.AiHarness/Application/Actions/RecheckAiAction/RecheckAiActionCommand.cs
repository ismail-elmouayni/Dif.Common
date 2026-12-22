using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Actions.RecheckAiAction;

/// <summary>Asks the capability to verify an uncertain action against the real state.</summary>
public sealed record RecheckAiActionCommand(Guid TenantId, Guid ActionId) : ICommand
{
    public string CommandType => nameof(RecheckAiActionCommand);
}
