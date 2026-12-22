namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>How a turn reaches the capabilities: the direct executor path (keyed providers) or the internal MCP transport (platform-managed).</summary>
public enum AiToolTransport
{
    Direct,
    Mcp,
}
