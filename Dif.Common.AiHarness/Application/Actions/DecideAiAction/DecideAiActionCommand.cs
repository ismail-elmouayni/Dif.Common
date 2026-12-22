using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Actions.DecideAiAction;

/// <summary>The human decision on an action awaiting confirmation. <see cref="AttestAccuracy"/> is required to transmit.</summary>
public sealed record DecideAiActionCommand(Guid TenantId, Guid ActionId, bool Approve, bool AttestAccuracy) : ICommand
{
    public string CommandType => nameof(DecideAiActionCommand);

    /// <summary>The attestation is not printed.</summary>
    public override string ToString() =>
        $"DecideAiActionCommand {{ TenantId = {TenantId}, ActionId = {ActionId}, Approve = {Approve}, AttestAccuracy = <redacted> }}";
}
