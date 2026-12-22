using Bunit;
using Dif.Common.AiHarness.Web;
using Dif.Common.AiHarness.Web.Components.Ui;
using Microsoft.AspNetCore.Components;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiTemplateSlotTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiPageHeader_WhenNoTemplate_ShouldRenderTitleSubtitleAndActions()
    {
        var page = _fixture.RenderComponent<AiPageHeader>(parameters => parameters
            .Add(p => p.Title, "Titre")
            .Add(p => p.Subtitle, "Sous-titre")
            .Add(p => p.Actions, builder => builder.AddMarkupContent(0, "<button>Action</button>")));

        Assert.Multiple(
            () => Assert.Equal("Titre", page.Find("h1").TextContent),
            () => Assert.Equal("Sous-titre", page.Find(".aih-page-subtitle").TextContent),
            () => Assert.Single(page.FindAll(".aih-page-actions button")));
    }

    [Fact]
    public void AiPageHeader_WhenHostTemplate_ShouldRenderTheTemplateInsteadOfThePackageMarkup()
    {
        _fixture.WithPageHeaderTemplate(model => builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-testid", "host-header");
            builder.AddContent(2, model.Title);
            builder.CloseElement();
        });

        var page = _fixture.RenderComponent<AiPageHeader>(parameters => parameters.Add(p => p.Title, "Titre hôte"));

        Assert.Multiple(
            () => Assert.Equal("Titre hôte", page.Find("[data-testid='host-header']").TextContent),
            () => Assert.Empty(page.FindAll(".aih-page-header")));
    }

    [Fact]
    public void AiCard_WhenHostTemplate_ShouldReceiveTheTitleAndTheContent()
    {
        _fixture.WithCardTemplate(model => builder =>
        {
            builder.OpenElement(0, "section");
            builder.AddAttribute(1, "data-testid", "host-card");
            builder.AddContent(2, model.Title);
            builder.AddContent(3, model.Content);
            builder.CloseElement();
        });

        var card = _fixture.RenderComponent<AiCard>(parameters => parameters
            .Add(p => p.Title, "Carte")
            .Add(p => p.ChildContent, builder => builder.AddMarkupContent(0, "<span>Contenu</span>")));

        Assert.Multiple(
            () => Assert.Contains("Carte", card.Find("[data-testid='host-card']").TextContent),
            () => Assert.Contains("Contenu", card.Find("[data-testid='host-card']").TextContent));
    }

    [Fact]
    public void AiCard_WhenNoTemplate_ShouldLabelTheSectionWithItsTitle()
    {
        var card = _fixture.RenderComponent<AiCard>(parameters => parameters
            .Add(p => p.Title, "Carte")
            .Add(p => p.ChildContent, builder => builder.AddMarkupContent(0, "<p>Contenu</p>")));

        var section = card.Find("section.aih-card");
        Assert.Equal(card.Find("h2").Id, section.GetAttribute("aria-labelledby"));
    }
}
