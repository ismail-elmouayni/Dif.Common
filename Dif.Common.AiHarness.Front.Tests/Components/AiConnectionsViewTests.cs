using System.Net;
using AngleSharp.Dom;
using Bunit;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Views;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The account page: its tabs, the provider the assistant uses, the other ones, the local assistant and the help that follows the open step.</summary>
public sealed class AiConnectionsViewTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Theory]
    [InlineData("", "api")]
    [InlineData("#cle", "api")]
    [InlineData("#mcp", "mcp")]
    public void AiConnectionsView_WhenOpenedWithAFragment_ShouldSelectItsTab_AC1_3(string fragment, string expected)
    {
        var view = _fixture.WithAccountPage().RenderAccountPage(fragment);

        var tab = view.Find("[role='tab'][aria-selected='true']");
        Assert.Multiple(
            () => Assert.Equal($"aih-account-tab-{expected}", tab.Id),
            () => Assert.Equal($"aih-account-panel-{expected}", tab.GetAttribute("aria-controls")),
            () => Assert.Equal($"aih-account-panel-{expected}", Assert.Single(view.FindAll("[role='tabpanel']:not([hidden])")).Id));
    }

    [Fact]
    public void AiConnectionsView_WhenArrowPressedOnATab_ShouldSelectTheNextOne_AC13_1()
    {
        var view = _fixture.WithProductName("Produit test").WithAccountPage().RenderAccountPage();

        view.Find("#aih-account-tab-api").KeyDown("ArrowRight");

        Assert.Multiple(
            () => Assert.Equal("true", view.Find("#aih-account-tab-mcp").GetAttribute("aria-selected")),
            () => Assert.Equal("-1", view.Find("#aih-account-tab-api").GetAttribute("tabindex")),
            () => Assert.Contains("Produit test", view.Find("#aih-account-tab-mcp small").TextContent));
    }

    [Fact]
    public void AiConnectionsView_WhenAProviderIsActive_ShouldShowItFirstAndTheOthersInOneList_AC2_AC3()
    {
        var view = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();

        Assert.Multiple(
            () => Assert.Equal("Anthropic", view.Find(".aih-main > .aih-provider--active").GetAttribute("data-provider")),
            () => Assert.Equal("connections.others", view.Find(".aih-box-head h2").TextContent),
            () => Assert.Equal("OpenAI", Assert.Single(view.FindAll(".aih-box > .aih-provider")).GetAttribute("data-provider")),
            () => Assert.Equal("help.one.title", view.Find("[data-testid='aih-help-top'] h2").TextContent));
    }

    [Fact]
    public void AiConnectionsView_WhenNoProviderIsConnected_ShouldAskToChooseOne_AC3_5()
    {
        var view = _fixture.WithAccountPage().RenderAccountPage();

        Assert.Multiple(
            () => Assert.Empty(view.FindAll(".aih-provider--active")),
            () => Assert.Equal("connections.choose", view.Find(".aih-box-head h2").TextContent),
            () => Assert.Equal("connections.needKey", view.Find(".aih-box-head p").TextContent),
            () => Assert.Equal(2, view.FindAll(".aih-box > .aih-provider").Count));
    }

    [Fact]
    public void AiConnectionsView_WhenAProviderIsOpened_ShouldFocusItsStepAndShowTheHelpForItsKey_AC7_2_AC13_2()
    {
        var view = _fixture.WithAccountPage(AiTestData.Connection(active: true, tools: true)).RenderAccountPage();

        view.Find("#aih-connect-OpenAI").Click();

        var link = view.Find("[data-testid='aih-key-page-OpenAI']");
        Assert.Multiple(
            () => Assert.Single(view.FindAll("[data-testid='aih-key-step-OpenAI']")),
            () => Assert.Equal("aih-step-OpenAI", Assert.Single(_fixture.FocusedIds)),
            () => Assert.Equal("help.key.title|OpenAI", view.Find("[data-testid='aih-help-top'] h2").TextContent),
            () => Assert.Equal("https://keys.test/openai", link.GetAttribute("href")),
            () => Assert.Equal("noopener noreferrer", link.GetAttribute("rel")),
            () => Assert.Equal("Facturation à l'usage.", view.Find("[data-testid='aih-billing-OpenAI']").TextContent));
    }

    [Fact]
    public void AiConnectionsView_WhenLocalAssistantIsOffered_ShouldShowItsStateAndItsHelp_AC6_1()
    {
        var view = _fixture.WithTenant(AiTestData.Tenant)
            .WithLocalStatus(AiTestData.LocalStatus("ModelMissing", provisional: true))
            .WithAccountPage()
            .RenderAccountPage();

        Assert.Multiple(
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-local-section'] .aih-state--warn")),
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-local-message']")),
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-local-flag']")),
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-help-local'] .aih-local-card")));
    }

    [Fact]
    public void AiConnectionsView_WhenLocalAssistantIsNotOffered_ShouldNotMentionIt_AC6_4()
    {
        var view = _fixture.WithTenant(AiTestData.Tenant)
            .WithLocalStatus(AiTestData.LocalStatus(offered: false))
            .WithAccountPage()
            .RenderAccountPage();

        Assert.Multiple(
            () => Assert.Empty(view.FindAll("[data-testid='aih-local-section']")),
            () => Assert.Empty(view.FindAll("[data-testid='aih-help-local']")));
    }

    [Fact]
    public void AiConnectionsView_WhenNoAnswer_ShouldShowTheUnavailableAlertAndRetry_AC11_1()
    {
        _fixture.Http.NoAnswer("GET", "/ai/providers");
        _fixture.WithAccountPage();
        var view = _fixture.RenderComponent<AiConnectionsView>();
        view.WaitForAssertion(() => Assert.Contains("common.unavailable", view.Find("[data-testid='aih-load-error']").TextContent));

        view.Find("[data-testid='aih-load-retry']").Click();

        view.WaitForAssertion(() => Assert.Equal(2, view.FindAll(".aih-provider").Count));
    }

    [Fact]
    public void AiConnectionsView_WhenProvidersFail_ShouldKeepTheMcpTabUsable_AC11_1()
    {
        _fixture.Http.NoAnswer("GET", "/ai/providers");

        var view = _fixture.WithAccountPage().RenderAccountPage("#mcp");

        Assert.Multiple(
            () => Assert.Equal("https://mcp.test/", view.Find("input.aih-address-field").GetAttribute("value")),
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-mcp-empty']")),
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-load-error']")));
    }

    [Fact]
    public void AiConnectionsView_WhenAConnectionIsRevoked_ShouldAnnounceItInTheRegionOfThePage_AC10_3()
    {
        var connection = AiTestData.McpConnection("Claude");
        _fixture.Http.Answer("GET", "/ai/mcp/connections", HttpStatusCode.OK, AiTestData.Paged(1, connection));
        _fixture.Http.Answer("DELETE", $"/ai/mcp/connections/{connection.Id:D}", HttpStatusCode.NoContent);
        var view = _fixture.WithAccountPage().RenderAccountPage("#mcp");
        var before = view.Find("[data-testid='aih-page-message']").TextContent;
        view.Find("[data-testid='aih-mcp-revoke']").Click();

        view.Find("[role='dialog'] .aih-button--danger").Click();

        view.WaitForAssertion(() => Assert.Equal("mcp.revoke.status|Claude", view.Find("[data-testid='aih-page-message']").TextContent));
        Assert.Multiple(
            () => Assert.Empty(before),
            () => Assert.Equal("status", view.Find(".aih-page > .aih-done").GetAttribute("role")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AiConnectionsView_WhenMcpHelpIsShown_ShouldLinkTheAdministrationOnlyForAnAdministrator_AC9_2(bool administrator)
    {
        var view = _fixture.WithTenant(AiTestData.Tenant, administrator).WithAccountPage().RenderAccountPage("#mcp");

        var expected = administrator ? new[] { _fixture.Host.PolicyUrl(AiTestData.Tenant) } : [];
        Assert.Equal(expected, view.FindAll("[data-testid='aih-mcp-policy-link']").Select(link => link.GetAttribute("href")));
    }

    [Fact]
    public void AiConnectionsView_WhenAnotherMcpClientIsChosen_ShouldChangeTheLabelAndTheSteps_AC8_1_AC9_1_AC9_3()
    {
        var view = _fixture.WithProductName("Produit test").WithAccountPage().RenderAccountPage("#mcp");

        view.Find("[data-testid='aih-mcp-client-ChatGpt']").Change("ChatGpt");

        Assert.Multiple(
            () => Assert.Equal("mcp.address.for|mcp.client.chatgpt", view.Find(".aih-field label[for^='aih-mcp-url']").TextContent),
            () => Assert.Equal("mcp.help.how|mcp.client.chatgpt", view.Find("[data-testid='aih-mcp-steps'] h2").TextContent),
            () => Assert.Contains("mcp.help.step2.chatgpt", view.Find("[data-testid='aih-mcp-steps']").TextContent),
            () => Assert.Contains("mcp.help.step3|Produit test", view.Find("[data-testid='aih-mcp-steps']").TextContent),
            () => Assert.Equal("mcp.help.sees.text|Produit test", view.Find("[data-testid='aih-mcp-sees'] p").TextContent),
            () => Assert.Equal("mcp.transferNotice", view.Find("[data-testid='aih-mcp-data'] p").TextContent),
            () => Assert.StartsWith("https://help.openai.com", view.Find("[data-testid='aih-mcp-doc']").GetAttribute("href")));
    }
}
