using System.Net;
using Bunit;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiProviderCardTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IRenderedComponent<AiProviderCard> Render(AiConnectionResponse? connection = null) =>
        _fixture.RenderProviderCard(AiTestData.AnthropicInfo(), connection);

    [Fact]
    public void AiProviderCard_WhenFolded_ShouldShowTheSummaryAndAToggleThatControlsThePanel()
    {
        var card = Render();

        var toggle = card.Find("[data-testid='aih-provider-toggle-Anthropic']");
        Assert.Multiple(
            () => Assert.Equal("false", toggle.GetAttribute("aria-expanded")),
            () => Assert.Equal("provider.toggle.connect", toggle.TextContent.Trim()),
            () => Assert.Empty(card.FindAll(".aih-wizard")));
    }

    [Fact]
    public void AiProviderCard_WhenOpened_ShouldStartOnTheConsentStepWithTheContinueButtonDisabled()
    {
        var card = Render();

        card.Find("[data-testid='aih-provider-toggle-Anthropic']").Click();

        Assert.Multiple(
            () => Assert.Equal("step", card.Find(".aih-stepper-item[aria-current='step']").GetAttribute("aria-current")),
            () => Assert.NotNull(card.Find(".aih-step button.aih-button--primary").GetAttribute("disabled")),
            () => Assert.Equal("provider.step.key", card.Find("h4.aih-step-title").TextContent));
    }

    [Fact]
    public void AiProviderCard_WhenConsentGiven_ShouldEnableTheContinueButton()
    {
        var card = Render();
        card.Find("[data-testid='aih-provider-toggle-Anthropic']").Click();

        card.Find("[data-testid='aih-consent-Anthropic']").Change(true);

        Assert.Null(card.Find(".aih-step button.aih-button--primary").GetAttribute("disabled"));
    }

    [Fact]
    public void AiProviderCard_WhenDeletionAsked_ShouldOpenAConfirmationDialogWithCancelFocused()
    {
        var card = Render(AiTestData.Connection(active: true));
        card.Find("[data-testid='aih-provider-toggle-Anthropic']").Click();

        card.Find("[id^='aih-provider-delete-']").Click();

        Assert.Multiple(
            () => Assert.Single(card.FindAll("[role='dialog']")),
            () => Assert.Equal("common.cancel", card.Find("[role='dialog'] button[data-autofocus]").TextContent));
    }
}
