using Dif.Common.AiHarness.Contracts;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Actions.ListAiActions;

/// <summary>
/// The tenant's action log for its administrator, one page, newest first. <see cref="Status"/> and <see cref="AccessMode"/> are optional filters given by
/// their names (<see cref="AiNames.AccessModes"/> for the access mode).
/// </summary>
public sealed record ListAiActionsQuery(
    Guid TenantId,
    Guid? UserId = null,
    string? Status = null,
    string? AccessMode = null,
    bool WithFindings = false,
    int Page = 1,
    int PageSize = 50) : IQuery<AiPagedResponse<AiActionAuditResponse>>;
