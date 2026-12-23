namespace Dif.Common.Auth.Tests.Support;

/// <summary>Fixed clock for deterministic timestamps in handler tests.</summary>
public sealed class FakeClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
