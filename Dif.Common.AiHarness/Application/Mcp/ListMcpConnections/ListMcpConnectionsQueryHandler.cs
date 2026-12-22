using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Policy;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.ListMcpConnections;

public sealed class ListMcpConnectionsQueryHandler(
    IAiHostContext host,
    IAiTenantDirectory tenants,
    IAiMcpConnectionStore connections,
    IAiPolicyStore policies,
    AiMcpOptions options,
    TimeProvider clock) : IQueryHandler<ListMcpConnectionsQuery, AiPagedResponse<McpConnectionResponse>>
{
    public async Task<Result<AiPagedResponse<McpConnectionResponse>>> HandleAsync(ListMcpConnectionsQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, options.Limits.PageSize);
        IReadOnlyList<AiMcpConnection> items;
        int total;
        if (query.TenantId is { } tenantId)
        {
            if (host.TenantId != tenantId)
            {
                return Result.Fail<AiPagedResponse<McpConnectionResponse>>(AiPolicyFailures.TenantNotFound(tenantId));
            }

            if (!await AiTenantAccess.IsAdministratorAsync(host, tenants, tenantId, cancellationToken))
            {
                return Result.Fail<AiPagedResponse<McpConnectionResponse>>(
                    AiTenantAccess.NotAdministrator(AiServerTexts.Get("Access.AdminOnlyConnections")));
            }

            (items, total) = await connections.ListByTenantAsync(tenantId, page, pageSize, cancellationToken);
        }
        else
        {
            var userId = await host.ResolveUserIdAsync(cancellationToken);
            (items, total) = await connections.ListByUserAsync(userId, page, pageSize, cancellationToken);
        }

        // One unfiltered batch read for the page: the member is not established in the tenants of their connections.
        var tenantIds = items.Select(connection => connection.TenantId).Distinct().ToList();
        var policyByTenant = (await policies.FindManyUnfilteredAsync(tenantIds, cancellationToken)).ToDictionary(policy => policy.TenantId);
        var now = clock.GetUtcNow();
        var responses = new List<McpConnectionResponse>();
        foreach (var connection in items)
        {
            var policy = policyByTenant.GetValueOrDefault(connection.TenantId) ?? TenantAiPolicy.Create(connection.TenantId);
            var name = await tenants.FindTenantNameAsync(connection.TenantId, cancellationToken) ?? string.Empty;
            responses.Add(McpConnectionMapping.ToResponse(connection, name, policy, now));
        }

        return Result.Ok(new AiPagedResponse<McpConnectionResponse>(responses, total, page, pageSize));
    }
}
