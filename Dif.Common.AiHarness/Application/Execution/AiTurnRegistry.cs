using System.Collections.Concurrent;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The turns running in this process, by conversation. It lets a stop cancel the provider call at once. A stop from another instance is still
/// honoured through the persisted stop instant, checked between the steps.
/// </summary>
public sealed class AiTurnRegistry
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _running = new();

    /// <summary>Registers a turn. Returns false when a turn already runs for the conversation, so two replies never overlap.</summary>
    public bool TryStart(Guid conversationId, CancellationTokenSource turn) => _running.TryAdd(conversationId, turn);

    public void Finish(Guid conversationId) => _running.TryRemove(conversationId, out _);

    /// <summary>Cancels the running turn of the conversation, if this process runs it. Returns false when none is running here.</summary>
    public bool Cancel(Guid conversationId)
    {
        if (!_running.TryGetValue(conversationId, out var turn))
        {
            return false;
        }

        try
        {
            turn.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }
}
