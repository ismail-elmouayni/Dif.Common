using Dif.Common.AiHarness.Domain.Connections;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The access decision for one capability: the effective decision (minimum of policy and member right) and, when it is forbidden, the stable reason
/// code. <see cref="Connection"/> is the usable connection when the access is not forbidden by the connection itself.
/// </summary>
public sealed record AiAccessVerdict(
    AiPolicyDecision Decision,
    string? ReasonCode,
    AiProviderConnection? Connection,
    AiMcpConnection? McpConnection = null);
