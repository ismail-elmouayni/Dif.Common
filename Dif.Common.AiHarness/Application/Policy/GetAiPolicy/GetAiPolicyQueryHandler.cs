using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Policy.GetAiPolicy;

public sealed class GetAiPolicyQueryHandler(
    IAiHostContext host,
    IAiTenantDirectory tenants,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry) : IQueryHandler<GetAiPolicyQuery, AiPolicyResponse>
{
    public async Task<Result<AiPolicyResponse>> HandleAsync(GetAiPolicyQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiPolicyResponse>(AiPolicyFailures.TenantNotFound(query.TenantId));
        }

        if (!await AiTenantAccess.IsAdministratorAsync(host, tenants, query.TenantId, cancellationToken))
        {
            return Result.Fail<AiPolicyResponse>(AiTenantAccess.NotAdministrator(AiServerTexts.Get("Access.AdminOnlyPolicyRead")));
        }

        var policy = await policies.FindAsync(query.TenantId, cancellationToken) ?? TenantAiPolicy.Create(query.TenantId);
        return Result.Ok(AiPolicyMapping.ToResponse(policy, AiPolicyCombinations.From(registry)));
    }
}
