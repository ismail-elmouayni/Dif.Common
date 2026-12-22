namespace Dif.Common.AiHarness.Application.Mcp;

/// <summary>Counts the external calls per connection and per user. The host or the MCP infrastructure implements it.</summary>
public interface IMcpRateLimiter
{
    /// <summary>Counts one call. Returns null when the call is allowed, or the delay before a retry when a limit is reached.</summary>
    TimeSpan? TryAcquire(Guid connectionId, Guid userId);
}
