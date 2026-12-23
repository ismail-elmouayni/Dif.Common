namespace Dif.Common.Auth.Infrastructure;

using System.Security.Cryptography;
using System.Text;
using Dif.Common.Auth.Application;
using Microsoft.Extensions.Caching.Memory;

/// <summary>
/// Recovery emails per normalized address per hour. The cache key is a keyed hash of the address under a per-process secret, so the
/// address never appears in memory keys; the answer is the same for known and unknown addresses. The counter is process-local (single
/// instance, documented in the deployment notes).
/// </summary>
public sealed class RecoveryThrottle(IMemoryCache cache, PasswordResetOptions options) : IRecoveryThrottle
{
    private static readonly TimeSpan _window = TimeSpan.FromHours(1);
    private static readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);

    public bool TryAcquire(string normalizedEmail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);
        var key = Convert.ToBase64String(HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes(normalizedEmail)));
        var counter = cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _window;
            return new Counter();
        })!;
        return Interlocked.Increment(ref counter.Count) <= options.RequestsPerAddressPerHour;
    }

    private sealed class Counter
    {
        public int Count;
    }
}
