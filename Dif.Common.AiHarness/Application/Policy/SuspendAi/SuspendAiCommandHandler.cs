using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Policy.SuspendAi;

public sealed class SuspendAiCommandHandler(
    IAiHostContext host,
    IAiTenantDirectory tenants,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry,
    IAiAuditStore audit,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SuspendAiCommand, AiPolicyResponse>
{
    public async Task<Result<AiPolicyResponse>> HandleAsync(SuspendAiCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiPolicyResponse>(AiPolicyFailures.TenantNotFound(command.TenantId));
        }

        if (!await AiTenantAccess.IsAdministratorAsync(host, tenants, command.TenantId, cancellationToken))
        {
            return Result.Fail<AiPolicyResponse>(AiTenantAccess.NotAdministrator(AiServerTexts.Get("Access.AdminOnlySuspend")));
        }

        var existing = await policies.FindAsync(command.TenantId, cancellationToken);
        var policy = existing ?? TenantAiPolicy.Create(command.TenantId);
        policy.Suspend(clock.GetUtcNow());
        if (existing is null)
        {
            policies.Add(policy);
        }

        audit.Record(command.TenantId, "ai.policy.suspended", "TenantAiPolicy", command.TenantId.ToString(), "{}");
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (AiConcurrentChangeException)
        {
            return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Conflict(AiServerTexts.Get("Policy.Conflict")));
        }

        return Result.Ok(AiPolicyMapping.ToResponse(policy, AiPolicyCombinations.From(registry)));
    }
}
