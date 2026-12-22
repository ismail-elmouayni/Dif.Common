using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Policy.GetAiTenantStatus;

/// <summary>
/// The tenant's AI state for any member: enabled and suspension flags, the allowed providers and the caller's own effective delegation (the minimum of
/// the tenant policy and the caller's rights).
/// </summary>
public sealed record GetAiTenantStatusQuery(Guid TenantId) : IQuery<AiTenantStatusResponse>;
