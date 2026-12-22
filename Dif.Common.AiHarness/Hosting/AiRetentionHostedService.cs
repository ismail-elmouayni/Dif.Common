using System.Diagnostics;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dif.Common.AiHarness.Hosting;

/// <summary>
/// Purges the assistant conversations and their messages once their retention has passed, and, when the external MCP server is enabled, the ended
/// connections and the unused dynamically registered clients. It runs without an ambient tenant: the stores purge across tenants by design. The
/// action audit rows are not deleted: they follow the host's audit retention. One iteration every day, the first one a minute after start; each
/// iteration opens its root activity as set in <see cref="AiRetentionOptions"/>.
/// </summary>
public sealed partial class AiRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    AiMcpOptions mcp,
    AiRetentionOptions retention,
    TimeProvider clock,
    ILogger<AiRetentionHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan _firstRunDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan _endedRetention = TimeSpan.FromDays(30);
    private static readonly TimeSpan _unusedConnectionAge = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(_firstRunDelay, stoppingToken);
        using var timer = new PeriodicTimer(_interval, clock);
        do
        {
            await RunOnceSafelyAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Purges the external MCP connections that ended more than 30 days ago, the connections never exchanged after an hour, and the dynamically
    /// registered clients without a connection after <c>UnusedClientDays</c>, at most <c>MaxUnusedClients</c> per run. Nothing runs when the external
    /// server is disabled. Returns the number of connections and clients deleted.
    /// </summary>
    public async Task<int> PurgeMcpAsync(CancellationToken cancellationToken)
    {
        if (!mcp.Enabled)
        {
            return 0;
        }

        using var scope = scopeFactory.CreateScope();
        var now = clock.GetUtcNow();
        var connections = scope.ServiceProvider.GetRequiredService<IAiMcpConnectionStore>();
        var purgedConnections = await connections.PurgeAsync(now - _endedRetention, now - _unusedConnectionAge, cancellationToken);
        var authorization = scope.ServiceProvider.GetRequiredService<IAiMcpAuthorizationServer>();
        var unused = await authorization.ListUnusedClientIdsAsync(
            now - TimeSpan.FromDays(mcp.Registration.UnusedClientDays),
            mcp.Registration.MaxUnusedClients,
            cancellationToken);
        foreach (var clientId in unused)
        {
            await authorization.DeleteClientAsync(clientId, cancellationToken);
        }

        return purgedConnections + unused.Count;
    }

    /// <summary>Deletes the conversations whose retention has passed, with their messages. Returns the number of conversations deleted.</summary>
    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var conversations = scope.ServiceProvider.GetRequiredService<IAiConversationStore>();
        return await conversations.PurgeExpiredAsync(clock.GetUtcNow(), cancellationToken);
    }

    /// <summary>One retention iteration: the conversations, then the external MCP purge. A failure is logged and retried at the next run.</summary>
    public async Task RunOnceSafelyAsync(CancellationToken stoppingToken)
    {
        using var activity = StartActivity();
        try
        {
            var deleted = await PurgeExpiredAsync(stoppingToken);
            if (deleted > 0)
            {
                LogPurged(logger, deleted);
            }

            var mcpDeleted = await PurgeMcpAsync(stoppingToken);
            if (mcpDeleted > 0)
            {
                LogMcpPurged(logger, mcpDeleted);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            LogPurgeFailed(logger, exception);
        }
    }

    /// <summary>The root activity of one iteration: a trace root, opened only when a listener is attached.</summary>
    private Activity? StartActivity()
    {
        var source = retention.ActivitySource;
        if (source is null || !source.HasListeners())
        {
            return null;
        }

        // StartActivity takes Activity.Current as the parent when none is given: an iteration is a trace root, so the ambient activity is cleared.
        Activity.Current = null;
        return source.StartActivity(retention.ActivityName, ActivityKind.Internal);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Assistant retention purged {ConversationCount} expired conversations.")]
    private static partial void LogPurged(ILogger logger, int conversationCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "External MCP retention purged {ItemCount} connections or clients.")]
    private static partial void LogMcpPurged(ILogger logger, int itemCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Assistant retention purge failed; it is retried at the next run.")]
    private static partial void LogPurgeFailed(ILogger logger, Exception exception);
}
