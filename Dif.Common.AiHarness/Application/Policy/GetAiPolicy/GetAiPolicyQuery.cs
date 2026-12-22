using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Policy.GetAiPolicy;

/// <summary>The tenant policy for its administrator. Every registered family and level is listed with its decision.</summary>
public sealed record GetAiPolicyQuery(Guid TenantId) : IQuery<AiPolicyResponse>;
