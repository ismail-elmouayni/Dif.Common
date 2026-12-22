using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.ListMcpConnections;

/// <summary>
/// The member's connections across tenants (no tenant given), or the connections of a tenant for its administrator (read-only). Never a token. The
/// state is computed from the connection and the tenant policy at the time of the query.
/// </summary>
public sealed record ListMcpConnectionsQuery(Guid? TenantId = null, int Page = 1, int PageSize = 50) : IQuery<AiPagedResponse<McpConnectionResponse>>;
