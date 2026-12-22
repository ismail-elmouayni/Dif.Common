namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// Opens the tool session of one turn. Each transport registers one factory; the turn picks the factory of its provider's transport. The MCP
/// implementation of the platform-managed transport lives in Infrastructure.
/// </summary>
public interface IAiToolSessionFactory
{
    AiToolTransport Transport { get; }

    Task<IAiToolSession> OpenAsync(AiTurnContext turn, CancellationToken cancellationToken);
}
