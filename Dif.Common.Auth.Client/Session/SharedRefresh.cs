namespace Dif.Common.Auth.Client.Session;

using System.Collections.Concurrent;

/// <summary>
/// One refresh per presented refresh token. A refresh token works once, so two callers that hold the same one must share one call: the first
/// starts it, the others await the same result. An answered result is kept for a while, so a caller that still holds the consumed token gets
/// the new tokens instead of a refusal.
/// </summary>
public sealed class SharedRefresh(TimeProvider? timeProvider = null)
{
    public static readonly TimeSpan SuccessRetention = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan RefusalRetention = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, Lazy<Task<OAuthTokenResult>>> _attempts = new(StringComparer.Ordinal);

    /// <param name="refresh">The call to make. Every waiter shares it, so it must not depend on the cancellation of one caller.</param>
    public Task<OAuthTokenResult> RefreshAsync(string refreshToken, Func<string, Task<OAuthTokenResult>> refresh)
    {
        ArgumentException.ThrowIfNullOrEmpty(refreshToken);
        ArgumentNullException.ThrowIfNull(refresh);
        return _attempts.GetOrAdd(refreshToken, key => new Lazy<Task<OAuthTokenResult>>(() => RunAsync(key, refresh))).Value;
    }

    private async Task<OAuthTokenResult> RunAsync(string refreshToken, Func<string, Task<OAuthTokenResult>> refresh)
    {
        OAuthTokenResult result;
        try
        {
            result = await refresh(refreshToken);
        }
        catch
        {
            _attempts.TryRemove(refreshToken, out _);
            throw;
        }

        if (result.Outcome == OAuthTokenOutcome.Unavailable)
        {
            // The refresh token was not consumed: the next caller must try again, not replay this failure.
            _attempts.TryRemove(refreshToken, out _);
            return result;
        }

        var retention = result.Outcome == OAuthTokenOutcome.Refreshed ? SuccessRetention : RefusalRetention;
        _ = Task.Delay(retention, _clock).ContinueWith(_ => _attempts.TryRemove(refreshToken, out Lazy<Task<OAuthTokenResult>>? _), TaskScheduler.Default);
        return result;
    }
}
