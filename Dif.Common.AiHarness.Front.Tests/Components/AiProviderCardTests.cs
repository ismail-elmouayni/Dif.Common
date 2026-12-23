using System.Net;
using AngleSharp.Dom;
using Bunit;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Presentation;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>One provider in the account page: its state, the key step, the model step and the confirmed deletion.</summary>
public sealed class AiProviderCardTests : IDisposable
{
    private const string _key = "sk-ant-secret";

    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiProviderCard_WhenActive_ShouldShowTheStateTheModelAndTheKeyEnding_AC2_1()
    {
        var page = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();

        Assert.Multiple(
            () => Assert.Equal("provider.used", page.Find(".aih-lead-head .aih-state").TextContent),
            () => Assert.Equal(new[] { "Claude petit", "provider.keyEnding|1234" }, page.FindAll("[data-testid='aih-facts-Anthropic'] dd").Select(fact => fact.TextContent)),
            () => Assert.Equal("false", page.Find("#aih-model-open-Anthropic").GetAttribute("aria-expanded")),
            () => Assert.Contains("ai-claude-mark.png", page.Find(".aih-lead-head img").GetAttribute("src")));
    }

    [Fact]
    public void AiProviderCard_WhenMonochrome_ShouldUseAThemeColouredMarkAndKeepTheProviderName()
    {
        // Arrange
        var page = _fixture.WithAccountPage().RenderAccountPage();

        // Act
        var provider = page.Find("[data-provider='OpenAI']");

        // Assert
        Assert.Multiple(
            () => Assert.Contains("OpenAI", provider.QuerySelector("h3")!.TextContent),
            () => Assert.Contains("ai-chatgpt-mark.png", provider.QuerySelector("img.aih-mark--monochrome")!.GetAttribute("src")),
            () => Assert.Equal("true", provider.QuerySelector(".aih-mark--monochrome")!.GetAttribute("aria-hidden")));
    }

    [Fact]
    public void AiProviderCard_WhenKeyStepIsOpen_ShouldMaskTheKeyAndLabelTheFieldAndTheConsent_AC4_1()
    {
        var page = _fixture.WithAccountPage().RenderAccountPage();

        page.Find("#aih-connect-Anthropic").Click();

        var field = page.Find("#aih-key-Anthropic");
        Assert.Multiple(
            () => Assert.Equal("password", field.GetAttribute("type")),
            () => Assert.Equal("off", field.GetAttribute("autocomplete")),
            () => Assert.Equal("provider.key.label|Claude", page.Find("label[for='aih-key-Anthropic']").TextContent),
            () => Assert.False(page.Find("#aih-consent-Anthropic").HasAttribute("checked")),
            () => Assert.Empty(page.FindAll("#aih-connect-Anthropic")));
    }

    [Fact]
    public void AiProviderCard_WhenSavedWithoutAKey_ShouldMarkTheFieldAndSendNothing_AC4_2()
    {
        var page = _fixture.WithAccountPage().RenderAccountPage();
        page.Find("#aih-connect-Anthropic").Click();

        page.Find("[data-testid='aih-key-step-Anthropic']").Submit();

        var error = page.Find("[data-testid='aih-save-error-Anthropic']");
        Assert.Multiple(
            () => Assert.Equal("provider.key.empty", error.TextContent.Trim()),
            () => Assert.Equal("alert", error.GetAttribute("role")),
            () => Assert.Equal("true", page.Find("#aih-key-Anthropic").GetAttribute("aria-invalid")),
            () => Assert.Contains(error.Id!, page.Find("#aih-key-Anthropic").GetAttribute("aria-describedby")!),
            () => Assert.Empty(_fixture.Http.RequestsTo("PUT", "/ai/connections/Anthropic")));
    }

    [Fact]
    public void AiProviderCard_WhenKeyIsAccepted_ShouldRemoveItFromThePageAndOpenTheModelStep_AC4_6()
    {
        _fixture.Http.Answer("PUT", "/ai/connections/Anthropic", HttpStatusCode.OK, AiTestData.Connection(status: "Connecting"));
        var page = _fixture.WithAccountPage().RenderAccountPage();
        page.Find("#aih-connect-Anthropic").Click();
        page.Find("#aih-key-Anthropic").Input(_key);
        page.Find("#aih-consent-Anthropic").Change(true);

        page.Find("[data-testid='aih-key-step-Anthropic']").Submit();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='aih-model-step-Anthropic']")));
        Assert.Multiple(
            () => Assert.Single(_fixture.Http.RequestsTo("PUT", "/ai/connections/Anthropic")),
            () => Assert.DoesNotContain(_key, page.Markup),
            () => Assert.Equal("provider.key.saved", page.Find("[data-testid='aih-page-message']").TextContent));
    }

    [Fact]
    public void AiProviderCard_WhenModelStepIsOpen_ShouldListCompatibleFirstWithOneActionAndTheHelp_AC5_1_AC5_3_AC5_8_AC7_3()
    {
        var page = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();

        page.Find("#aih-model-open-Anthropic").Click();

        Assert.Multiple(
            () => Assert.Equal(new[] { "claude-small", "claude-new", "claude-old" }, page.FindAll(".aih-models label").Select(row => row.GetAttribute("data-model"))),
            () => Assert.True(page.Find("[data-model='claude-small'] input").HasAttribute("checked")),
            () => Assert.Contains("provider.models.recommended", page.Find("[data-model='claude-small']").TextContent),
            () => Assert.True(page.Find("[data-model='claude-old'] input").HasAttribute("disabled")),
            () => Assert.False(page.Find("[data-testid='aih-use-Anthropic']").HasAttribute("disabled")),
            () => Assert.Contains("provider.models.untestedNote", page.Find("[data-testid='aih-model-step-Anthropic']").TextContent),
            () => Assert.Equal(
                new[] { "provider.models.refresh", "provider.model.use", "common.cancel" },
                page.FindAll("[data-testid='aih-model-step-Anthropic'] button").Select(button => button.TextContent.Trim())),
            () => Assert.Equal("help.model.title", page.Find("[data-testid='aih-help-top'] h2").TextContent));
    }

    [Fact]
    public void AiProviderCard_WhenDeletionAsked_ShouldOpenAConfirmationDialogWithCancelFocused_AC14_2()
    {
        var page = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();

        page.Find("#aih-provider-delete-Anthropic").Click();

        Assert.Multiple(
            () => Assert.Single(page.FindAll("[role='dialog']")),
            () => Assert.Equal("common.cancel", page.Find("[role='dialog'] button[data-autofocus]").TextContent),
            () => Assert.Empty(_fixture.Http.RequestsTo("DELETE", "/ai/connections/Anthropic")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AiProviderCard_WhenKeyIsReplaced_ShouldStartFromTheStoredConsentAndShowItsDate_AC4_3(bool consented)
    {
        var page = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true, consented: consented)).RenderAccountPage();

        page.Find("#aih-key-open-Anthropic").Click();

        var expected = consented ? new[] { $"provider.consent.saved|{AiViewHelpers.FormatDate(AiTestData.Now)}" } : [];
        Assert.Multiple(
            () => Assert.Equal(consented, page.Find("#aih-consent-Anthropic").HasAttribute("checked")),
            () => Assert.Equal(expected, page.FindAll("[data-testid='aih-consent-date-Anthropic']").Select(date => date.TextContent)));
    }

    [Fact]
    public void AiProviderCard_WhenKeyIsBeingVerified_ShouldDisableTheStepAndAnnounceIt_AC4_4()
    {
        var gate = new TaskCompletionSource();
        _fixture.Http.AnswerAfter("PUT", "/ai/connections/Anthropic", HttpStatusCode.OK, gate.Task, AiTestData.Connection(status: "Connecting"));
        var page = _fixture.WithAccountPage().RenderAccountPage();
        page.Find("#aih-connect-Anthropic").Click();
        page.Find("#aih-key-Anthropic").Input(_key);
        page.Find("#aih-consent-Anthropic").Change(true);

        page.Find("[data-testid='aih-key-step-Anthropic']").Submit();

        page.WaitForAssertion(() => Assert.Equal("provider.key.verifying|Claude", page.Find("[data-testid='aih-key-step-Anthropic'] > [role='status']").TextContent));
        Assert.All(page.FindAll("[data-testid='aih-key-step-Anthropic'] :is(input, button)"), control => Assert.True(control.HasAttribute("disabled")));
        gate.SetResult();
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='aih-model-step-Anthropic']")));
    }

    [Fact]
    public void AiProviderCard_WhenTheListIsBeingRefreshed_ShouldKeepTheButtonFocusableAndIgnoreASecondClick_AC5_3()
    {
        var gate = new TaskCompletionSource();
        _fixture.Http.AnswerAfter("POST", "/ai/connections/Anthropic/models/refresh", HttpStatusCode.OK, gate.Task, AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible")));
        var page = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();
        page.Find("#aih-model-open-Anthropic").Click();

        page.Find("[data-testid='aih-models-refresh-Anthropic']").Click();
        page.Find("[data-testid='aih-models-refresh-Anthropic']").Click();

        var button = page.Find("[data-testid='aih-models-refresh-Anthropic']");
        Assert.Multiple(
            () => Assert.Equal("true", button.GetAttribute("aria-disabled")),
            () => Assert.False(button.HasAttribute("disabled")),
            () => Assert.Single(_fixture.Http.RequestsTo("POST", "/ai/connections/Anthropic/models/refresh")));
        gate.SetResult();
        page.WaitForAssertion(() => Assert.False(page.Find("[data-testid='aih-models-refresh-Anthropic']").HasAttribute("aria-disabled")));
    }
}
