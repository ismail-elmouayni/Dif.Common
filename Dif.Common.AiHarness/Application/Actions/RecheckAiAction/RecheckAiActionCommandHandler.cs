using System.Text.Json.Nodes;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions.RecheckAiAction;

/// <summary>
/// Settles an uncertain action from the real state: a completed verification moves it to Succeeded, a verification that finds nothing moves it to
/// Failed (a new confirmation is then possible). A verification still in progress leaves it to be checked again.
/// </summary>
public sealed class RecheckAiActionCommandHandler(
    IAiHostContext host,
    IAiActionStore actions,
    AiCapabilityRegistry registry,
    AiToolExecutor executor,
    IMediator mediator,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RecheckAiActionCommand, AiActionResponse>
{
    public async Task<Result<AiActionResponse>> HandleAsync(RecheckAiActionCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.TenantNotFound(command.TenantId));
        }

        var userId = await host.ResolveUserIdAsync(cancellationToken);
        var action = await actions.FindAsync(command.ActionId, userId, command.TenantId, cancellationToken);
        if (action is null)
        {
            return Result.Fail<AiActionResponse>(AiActionAccess.ActionNotFound(command.ActionId));
        }

        if (action.Status != AiActionStatus.NeedsVerification || !registry.TryGet(action.Capability, out var capability) || capability.VerifyAsync is null)
        {
            return Result.Ok(AiActionMapping.ToResponse(action));
        }

        var call = new AiCapabilityCall(
            command.TenantId,
            JsonNode.Parse(action.ArgumentsJson) ?? new JsonObject(),
            mediator,
            AttestAccuracy: false,
            Since: action.ConfirmedAt,
            Now: clock.GetUtcNow(),
            cancellationToken);
        var verification = await capability.VerifyAsync(call);
        var settled = verification.State switch
        {
            AiVerificationState.Succeeded => action.ResolveVerification(true, verification.Summary, verification.TargetIds),
            AiVerificationState.NotDone => action.ResolveVerification(false, verification.Summary, []),
            _ => null,
        };
        if (settled is not null)
        {
            executor.Audit(action);
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }

        return Result.Ok(AiActionMapping.ToResponse(action));
    }
}
