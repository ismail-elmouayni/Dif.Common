using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Mcp.CallMcpTool;

/// <summary>
/// One external tool call. The arguments are the client's: they never carry the tenant, the user or the connection. Transactional.
/// </summary>
public sealed record CallMcpToolCommand(string ToolName, string ArgumentsJson) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(CallMcpToolCommand);

    /// <summary>The arguments are business content: only their size is printed.</summary>
    public override string ToString() =>
        $"{nameof(CallMcpToolCommand)} {{ ToolName = {ToolName}, ArgumentsBytes = {ArgumentsJson?.Length ?? 0}, CommandType = {CommandType} }}";
}
