using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.UseCaseHandling.Handlers;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Mcp.GetMcpServerInfo;

public sealed class GetMcpServerInfoQueryHandler(AiMcpOptions options) : IQueryHandler<GetMcpServerInfoQuery, McpServerInfoResponse>
{
    public Task<Result<McpServerInfoResponse>> HandleAsync(GetMcpServerInfoQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Ok(new McpServerInfoResponse($"{options.PublicBaseUrl.TrimEnd('/')}/mcp", options.Enabled)));
}
