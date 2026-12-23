namespace Dif.Common.AiHarness.Web.Presentation;

/// <summary>A period of whole days, both included. A bound left out is open. <paramref name="Id"/> says which choice of the selector gave it.</summary>
public sealed record AiPeriod(string Id, DateOnly? From, DateOnly? Through)
{
    public const string AllId = "all";

    public const string CustomId = "custom";

    /// <summary>No date filter.</summary>
    public static AiPeriod All { get; } = new(AllId, null, null);

    public bool IsAll => From is null && Through is null;

    /// <summary>The ready-made choices of the selector on a given day.</summary>
    public static IReadOnlyList<AiPeriod> Choices(DateOnly today) =>
    [
        All,
        new("today", today, today),
        new("last7", today.AddDays(-6), today),
        new("last30", today.AddDays(-29), today),
        new("month", new DateOnly(today.Year, today.Month, 1), today),
    ];
}
