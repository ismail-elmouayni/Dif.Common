using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Local.GetLocalAiStatus;

/// <summary>
/// Maps the observed local status to the member's view. Not offered means the probe is not called. Technical availability grants no right: the policy
/// and the member's rights still decide every turn.
/// </summary>
public sealed class GetLocalAiStatusQueryHandler(
    IAiHostContext host,
    LocalAiModelOptions options,
    ILocalAiStatusProvider statusProvider,
    TimeProvider clock) : IQueryHandler<GetLocalAiStatusQuery, LocalAiStatusResponse>
{
    public async Task<Result<LocalAiStatusResponse>> HandleAsync(GetLocalAiStatusQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<LocalAiStatusResponse>(new NotFoundError("The tenant was not found.", "Tenant", query.TenantId.ToString()));
        }

        if (!options.Offered)
        {
            return Result.Ok(new LocalAiStatusResponse(
                Offered: false,
                State: AiNames.LocalStates.InferenceError,
                Message: "The local assistant is not offered on this environment.",
                ServiceReachable: false,
                ModelReady: false,
                ModelId: null,
                ModelVersion: null,
                Quantization: null,
                Engine: null,
                Provisional: false,
                EvaluationMode: false,
                Compatible: false,
                CheckedAt: clock.GetUtcNow()));
        }

        var status = await statusProvider.GetStatusAsync(cancellationToken);
        return Result.Ok(new LocalAiStatusResponse(
            Offered: true,
            State: status.State,
            Message: status.Message,
            ServiceReachable: status.ServiceReachable,
            ModelReady: status.ModelReady,
            ModelId: status.ModelId,
            ModelVersion: status.ModelVersion,
            Quantization: status.Quantization,
            Engine: status.Engine,
            Provisional: status.Provisional,
            EvaluationMode: options.EvaluationMode,
            Compatible: options.Compatible,
            CheckedAt: status.CheckedAt));
    }
}
