using Bunit;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiWebTextsTests : IDisposable
{
    private readonly AiWebFixture _fixture = new(frenchTexts: true);

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiDialog_WhenPackageTexts_ShouldLabelTheCloseButtonInFrench()
    {
        var dialog = _fixture.RenderComponent<AiDialog>(parameters => parameters.Add(p => p.Title, "Assistant IA"));

        Assert.Equal("Fermer", dialog.Find("[data-testid='aih-dialog-close']").TextContent.Trim());
    }

    [Fact]
    public void AiPagination_WhenPackageTexts_ShouldShowThePageStatusInFrench()
    {
        var pagination = _fixture.RenderComponent<AiPagination>(parameters => parameters
            .Add(p => p.Page, 2)
            .Add(p => p.PageSize, 20)
            .Add(p => p.TotalCount, 45));

        Assert.Multiple(
            () => Assert.Equal("Page 2 sur 3", pagination.Find(".aih-pagination-status").TextContent),
            () => Assert.Equal("Précédent", pagination.FindAll("button")[0].TextContent.Trim()),
            () => Assert.Equal("Suivant", pagination.FindAll("button")[1].TextContent.Trim()));
    }
}
