using Bunit;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiPageNumbersTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Theory]
    [InlineData(1, 1, "")]
    [InlineData(2, 3, "1 [2] 3")]
    [InlineData(7, 7, "1 2 3 4 5 6 [7]")]
    [InlineData(4, 10, "1 2 3 [4] 5 … 10")]
    [InlineData(5, 10, "1 … 4 [5] 6 … 10")]
    [InlineData(7, 10, "1 … 6 [7] 8 9 10")]
    public void AiPageNumbers_WhenRendered_ShouldShowTheEndsAndTheNeighboursOfThePage_AC7_4(int page, int pages, string expected)
    {
        var view = _fixture.RenderComponent<AiPageNumbers>(parameters => parameters
            .Add(p => p.Label, "Pages")
            .Add(p => p.Page, page)
            .Add(p => p.PageSize, 20)
            .Add(p => p.TotalCount, pages * 20));

        var shown = view.FindAll(".aih-page-number").Select(item => item.HasAttribute("aria-current") ? $"[{item.TextContent}]" : item.TextContent);
        Assert.Equal(expected, string.Join(' ', shown));
    }
}
