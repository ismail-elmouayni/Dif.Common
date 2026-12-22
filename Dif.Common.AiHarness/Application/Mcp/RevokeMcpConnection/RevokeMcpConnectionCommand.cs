using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Mcp.RevokeMcpConnection;

/// <summary>Revokes one of the caller's external connections: the member's own, never another's. Transactional.</summary>
public sealed record RevokeMcpConnectionCommand(Guid ConnectionId) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(RevokeMcpConnectionCommand);
}
