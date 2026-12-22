using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Local.GetLocalAiStatus;

/// <summary>The state of the local assistant for the tenant of the request. Any member may read it; it grants no right.</summary>
public sealed record GetLocalAiStatusQuery(Guid TenantId) : IQuery<LocalAiStatusResponse>;
