using System.Threading.RateLimiting;
using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Options;

namespace Dif.Common.AiHarness.Mcp;

/// <summary>
/// Sliding-window limits of the tool calls: one partition per connection and one per user, each counted in the same window. A call beyond a limit is
/// refused with the delay before the next permit (<c>rate_limited</c>); a refused call still counts.
/// </summary>
public sealed class McpRateLimiter : IMcpRateLimiter, IDisposable
{
    private static readonly TimeSpan _window = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _fallbackRetry = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> _connections;
    private readonly PartitionedRateLimiter<string> _users;

    public McpRateLimiter(AiMcpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _connections = Partitioned(options.Limits.CallsPerMinutePerConnection);
        _users = Partitioned(options.Limits.CallsPerMinutePerUser);
    }

    public TimeSpan? TryAcquire(Guid connectionId, Guid userId)
    {
        using var connection = _connections.AttemptAcquire(connectionId.ToString("N"));
        if (!connection.IsAcquired)
        {
            return RetryAfter(connection);
        }

        using var user = _users.AttemptAcquire(userId.ToString("N"));
        return user.IsAcquired ? null : RetryAfter(user);
    }

    public void Dispose()
    {
        _connections.Dispose();
        _users.Dispose();
    }

    private static PartitionedRateLimiter<string> Partitioned(int permitsPerWindow) =>
        PartitionedRateLimiter.Create<string, string>(key => RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = permitsPerWindow,
            Window = _window,
            SegmentsPerWindow = 6,
            QueueLimit = 0,
        }));

    private static TimeSpan RetryAfter(RateLimitLease lease) =>
        lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? retry : _fallbackRetry;
}
