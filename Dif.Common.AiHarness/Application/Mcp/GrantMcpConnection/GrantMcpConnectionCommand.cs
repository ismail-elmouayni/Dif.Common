using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;

namespace Dif.Common.AiHarness.Application.Mcp.GrantMcpConnection;

/// <summary>The consent of the signed-in member for one client and one tenant. The membership is checked again by the consent flow. Transactional.</summary>
public sealed record GrantMcpConnectionCommand(Guid TenantId, string ClientId, IReadOnlyList<string> Scopes) : ICommand, ITransactionalRequest
{
    public string CommandType => nameof(GrantMcpConnectionCommand);
}

public sealed record GrantedMcpConnection(Guid ConnectionId);
