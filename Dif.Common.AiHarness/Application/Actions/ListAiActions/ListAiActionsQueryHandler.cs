using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Actions.ListAiActions;

public sealed class ListAiActionsQueryHandler(IAiHostContext host, IAiTenantDirectory tenants, IAiActionStore actions)
    : IQueryHandler<ListAiActionsQuery, AiPagedResponse<AiActionAuditResponse>>
{
    private const int _maxPageSize = 100;

    public async Task<Result<AiPagedResponse<AiActionAuditResponse>>> HandleAsync(ListAiActionsQuery query, CancellationToken cancellationToken)
    {
        if (host.TenantId != query.TenantId)
        {
            return Result.Fail<AiPagedResponse<AiActionAuditResponse>>(AiActionAccess.TenantNotFound(query.TenantId));
        }

        if (!await AiTenantAccess.IsAdministratorAsync(host, tenants, query.TenantId, cancellationToken))
        {
            return Result.Fail<AiPagedResponse<AiActionAuditResponse>>(AiTenantAccess.NotAdministrator(AiServerTexts.Get("Access.AdminOnlyActionLog")));
        }

        AiActionStatus? status = null;
        if (query.Status is not null)
        {
            if (!Enum.TryParse<AiActionStatus>(query.Status, ignoreCase: true, out var parsed))
            {
                return Result.Fail<AiPagedResponse<AiActionAuditResponse>>(AiActionAccess.Invalid(AiServerTexts.Get("Action.UnknownStatus"), nameof(query.Status)));
            }

            status = parsed;
        }

        AiAccessMode? accessMode = null;
        if (query.AccessMode is not null)
        {
            if (!Enum.TryParse<AiAccessMode>(query.AccessMode, ignoreCase: true, out var parsedMode))
            {
                return Result.Fail<AiPagedResponse<AiActionAuditResponse>>(AiActionAccess.Invalid(AiServerTexts.Get("Action.UnknownAccessMode"), nameof(query.AccessMode)));
            }

            accessMode = parsedMode;
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, _maxPageSize);
        var (items, total) = await actions.ListAsync(
            query.TenantId,
            query.UserId,
            status,
            page,
            pageSize,
            cancellationToken,
            accessMode,
            query.WithFindings);
        return Result.Ok(new AiPagedResponse<AiActionAuditResponse>(items.Select(AiActionMapping.ToAuditResponse).ToList(), total, page, pageSize));
    }
}
