using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.GetMcpServerInfo;

/// <summary>Where the member points an external client: the public address of the MCP server, and whether it is offered here.</summary>
public sealed record GetMcpServerInfoQuery : IQuery<McpServerInfoResponse>;
