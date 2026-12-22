using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Actions.GetAiAction;

/// <summary>One action of the caller in the tenant, with its real state. Only the caller's own actions are found.</summary>
public sealed record GetAiActionQuery(Guid TenantId, Guid ActionId) : IQuery<AiActionResponse>;
