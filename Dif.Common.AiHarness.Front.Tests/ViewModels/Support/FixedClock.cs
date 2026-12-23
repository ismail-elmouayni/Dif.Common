namespace Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

/// <summary>A clock that stays on one instant, in UTC, for the relative dates.</summary>
public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => now;
}
