using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Policy;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Policy.GetAiTenantStatus;

public sealed class GetAiTenantStatusQueryHandler(
    IAiHostContext host,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry) : IQueryHandler<GetAiTenantStatusQuery, AiTenantStatusResponse>
{
    public async Task<Result<AiTenantStatusResponse>> HandleAsync(GetAiTenantStatusQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiTenantStatusResponse>(AiPolicyFailures.TenantNotFound(query.TenantId));
        }

        var rights = await host.GetRightsAsync(cancellationToken);
        var policy = await policies.FindAsync(query.TenantId, cancellationToken) ?? TenantAiPolicy.Create(query.TenantId);
        var delegation = AiPolicyCombinations.From(registry)
            .Select(combination =>
            {
                var requiresWrite = registry.All.Any(capability =>
                    capability.Family.Equals(combination.Family) && capability.Level == combination.Level && capability.Right == AiRequiredRight.Write);
                var policyDecision = policy.IsOperational && policy.AllowedProviders.Count > 0
                    ? policy.RuleFor(combination.Family, combination.Level)
                    : AiPolicyDecision.Forbidden;
                var effective = AiAccessEvaluator.Effective(policyDecision, AiMemberRightDecision.Decide(rights, requiresWrite));
                return new AiDelegationDto(combination.Family.Name, combination.Level.ToString(), effective.ToString());
            })
            .ToList();

        return Result.Ok(new AiTenantStatusResponse(
            policy.Enabled,
            policy.SuspendedAt is not null,
            policy.AllowedProviders.Select(provider => provider.Value).ToList(),
            delegation,
            policy.AllowExternalMcpClients));
    }
}
