using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Web.Components.Shared.Review;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiReviewReportTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiReviewReport_WhenNoFindingsAndNoChecks_ShouldRenderNothing_AC7_1()
    {
        var report = _fixture.RenderComponent<AiReviewReport>();

        Assert.Empty(report.FindAll("[data-testid='aih-review']"));
    }

    [Fact]
    public void AiReviewReport_WhenFindingAndCheckGiven_ShouldListBothWithTheirStates_AC7_1()
    {
        var report = _fixture.RenderComponent<AiReviewReport>(parameters => parameters
            .Add(p => p.Items, [new AiReviewItemDto("unknown", AiNames.Severities.Warning, "Amount differs", "ai")])
            .Add(p => p.Checks, [new AiReviewCheckDto("balance", "Passed")]));

        Assert.Multiple(
            () => Assert.NotNull(report.Find("[data-testid='aih-review']")),
            () => Assert.Equal(AiNames.Severities.Warning, report.Find("li[data-severity]").GetAttribute("data-severity")),
            () => Assert.Contains("Amount differs", report.Markup, StringComparison.Ordinal),
            () => Assert.Equal("Passed", report.Find("li[data-state]").GetAttribute("data-state")));
    }
}
