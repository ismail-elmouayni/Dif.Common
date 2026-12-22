using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Actions.ListPendingAiActions;

/// <summary>The caller's pending confirmations in the tenant, with an exact count. The stored review is read, not recomputed.</summary>
public sealed record ListPendingAiActionsQuery(Guid TenantId) : IQuery<PendingAiActionsResponse>;
