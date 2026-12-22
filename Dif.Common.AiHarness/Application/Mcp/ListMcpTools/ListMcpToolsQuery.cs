using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Application.Mcp.ListMcpTools;

/// <summary>The tools offered to the external client for the established identity.</summary>
public sealed record ListMcpToolsQuery : IQuery<IReadOnlyList<McpToolDescriptor>>;
