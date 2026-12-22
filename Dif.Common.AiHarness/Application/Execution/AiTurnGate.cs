using System.Diagnostics;

namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The concurrency of a platform-managed assistant, per process: <c>maxConcurrentTurns</c> turns run, at most <c>queueMax</c> wait, and a wait
/// longer than <c>queueTimeout</c> ends as busy. The queue wait is measured and is not part of the turn clock, which starts only once the lease is
/// held.
/// </summary>
public sealed class AiTurnGate : IDisposable
{
    private readonly SemaphoreSlim _slots;
    private readonly int _queueMax;
    private readonly TimeSpan _queueTimeout;
    private int _waiting;

    public AiTurnGate(int maxConcurrentTurns, int queueMax, TimeSpan queueTimeout)
    {
        var slots = Math.Max(1, maxConcurrentTurns);
        _slots = new SemaphoreSlim(slots, slots);
        _queueMax = Math.Max(0, queueMax);
        _queueTimeout = queueTimeout < TimeSpan.Zero ? TimeSpan.Zero : queueTimeout;
    }

    /// <summary>True while every turn slot is held. Used by a status probe to answer busy without calling the engine.</summary>
    public bool IsBusy => _slots.CurrentCount == 0;

    /// <summary>Takes a slot only if one is free right now, and never waits.</summary>
    public AiTurnLease? TryAcquireNow()
    {
        var waitStarted = Stopwatch.GetTimestamp();
        return _slots.Wait(TimeSpan.Zero) ? new AiTurnLease(_slots, Stopwatch.GetElapsedTime(waitStarted)) : null;
    }

    /// <summary>
    /// Takes a slot now, or waits in the bounded queue. Returns null when the queue is full or the wait times out: the caller reports the busy state
    /// and makes no model call. Cancellation propagates as <see cref="OperationCanceledException"/>.
    /// </summary>
    public async Task<AiTurnLease?> TryAcquireAsync(CancellationToken cancellationToken)
    {
        var waitStarted = Stopwatch.GetTimestamp();
        if (await _slots.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            return new AiTurnLease(_slots, Stopwatch.GetElapsedTime(waitStarted));
        }

        if (Interlocked.Increment(ref _waiting) > _queueMax)
        {
            Interlocked.Decrement(ref _waiting);
            return null;
        }

        try
        {
            var acquired = await _slots.WaitAsync(_queueTimeout, cancellationToken);
            return acquired ? new AiTurnLease(_slots, Stopwatch.GetElapsedTime(waitStarted)) : null;
        }
        finally
        {
            Interlocked.Decrement(ref _waiting);
        }
    }

    public void Dispose() => _slots.Dispose();
}

/// <summary>A held turn slot. Disposing it releases the slot once, whatever the outcome of the turn.</summary>
public sealed class AiTurnLease : IDisposable
{
    private SemaphoreSlim? _slots;

    internal AiTurnLease(SemaphoreSlim slots, TimeSpan queueWait)
    {
        _slots = slots;
        QueueWait = queueWait;
    }

    /// <summary>Time spent waiting for the slot (zero when it was free).</summary>
    public TimeSpan QueueWait { get; }

    public void Dispose()
    {
        var slots = Interlocked.Exchange(ref _slots, null);
        slots?.Release();
    }
}
