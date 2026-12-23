using Bunit;
using Dif.Common.AiHarness.Web.Components.Ui;
using Dif.Common.AiHarness.Web.Presentation;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiPeriodFilterTests : IDisposable
{
    private static readonly DateOnly _today = new(2026, 12, 23);

    private readonly AiWebFixture _fixture = new();
    private readonly List<AiPeriod> _chosen = [];

    public void Dispose() => _fixture.Dispose();

    [Theory]
    [InlineData("all", null, null)]
    [InlineData("today", "2026-12-23", "2026-12-23")]
    [InlineData("last7", "2026-12-17", "2026-12-23")]
    [InlineData("last30", "2026-11-24", "2026-12-23")]
    [InlineData("month", "2026-12-01", "2026-12-23")]
    public void AiPeriodFilter_WhenAChoiceIsClicked_ShouldApplyItAtOnceAndClose_AC7_8(string id, string? from, string? through)
    {
        var view = Open();

        view.Find($"[data-testid='aih-period-{id}']").Click();

        Assert.Multiple(
            () => Assert.Equal(new AiPeriod(id, Day(from), Day(through)), Assert.Single(_chosen)),
            () => Assert.Empty(view.FindAll("[data-testid='aih-period-panel']")));
    }

    [Fact]
    public void AiPeriodFilter_WhenTheDatesAreReversed_ShouldSayItAndRefuse_AC7_8()
    {
        var view = Open();

        view.Find("[data-testid='aih-period-from']").Change("2026-12-10");
        view.Find("[data-testid='aih-period-through']").Change("2026-12-01");

        Assert.Multiple(
            () => Assert.Equal("period.reversed", view.Find("[data-testid='aih-period-error']").TextContent),
            () => Assert.True(view.Find("[data-testid='aih-period-apply']").HasAttribute("disabled")),
            () => Assert.Empty(_chosen));
    }

    [Fact]
    public void AiPeriodFilter_WhenOneDateIsApplied_ShouldLeaveTheOtherBoundOpen_AC7_8()
    {
        var view = Open();
        view.Find("[data-testid='aih-period-from']").Change("2026-12-10");

        view.Find("[data-testid='aih-period-apply']").Click();

        Assert.Equal(new AiPeriod(AiPeriod.CustomId, new DateOnly(2026, 12, 10), null), Assert.Single(_chosen));
    }

    [Fact]
    public void AiPeriodFilter_WhenEscapeIsPressedOrTheOutsideClicked_ShouldCloseWithoutAChoice_AC7_8()
    {
        var view = Open();
        view.Find(".aih-period").KeyDown("Escape");
        var afterEscape = view.FindAll("[data-testid='aih-period-panel']").Count;
        view.Find("[data-testid='aih-period']").Click();

        view.Find(".aih-scrim").Click();

        Assert.Multiple(
            () => Assert.Equal(0, afterEscape),
            () => Assert.Empty(view.FindAll("[data-testid='aih-period-panel']")),
            () => Assert.Empty(_chosen));
    }

    private static DateOnly? Day(string? value) => value is null ? null : DateOnly.ParseExact(value, "yyyy-MM-dd");

    private IRenderedComponent<AiPeriodFilter> Open()
    {
        var view = _fixture.RenderComponent<AiPeriodFilter>(parameters => parameters
            .Add(p => p.Today, _today)
            .Add(p => p.ValueChanged, _chosen.Add));
        view.Find("[data-testid='aih-period']").Click();
        return view;
    }
}
