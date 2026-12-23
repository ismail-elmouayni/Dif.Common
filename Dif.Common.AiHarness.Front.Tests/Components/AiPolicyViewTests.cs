using System.Net;
using AngleSharp.Dom;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Policy;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The AI administration page: its header and tabs, the rights, the access, and the bar of the unsaved changes.</summary>
public sealed class AiPolicyViewTests : IDisposable
{
    private static readonly AiPolicyResponse _policy = AiTestData.Policy(
        enabled: true,
        suspendedAt: null,
        ["Anthropic"],
        AiTestData.Rule("Bank", "Read", "Allowed"),
        AiTestData.Rule("Bank", "Validate", "RequireConfirmation"),
        AiTestData.Rule("Bank", "Transmit", "Forbidden"));

    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiPolicyView_WhenCallerIsNotAdministrator_ShouldShowOnlyTheTitleAndTheReason_AC9_2()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/policy"), HttpStatusCode.Forbidden, new { message = "Interdit." });

        var view = _fixture.RenderPolicyPage();

        Assert.Multiple(
            () => Assert.Equal("policy.forbidden", view.Find("[data-testid='aih-policy-forbidden'] p").TextContent),
            () => Assert.Equal("policy.title", view.Find("h1").TextContent),
            () => Assert.Empty(view.FindAll("[role='tab'], button, .aih-state")),
            () => Assert.Single(_fixture.Http.Requests));
    }

    [Fact]
    public void AiPolicyView_WhenThePolicyCannotBeRead_ShouldOfferToTryAgain_AC9_1()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/policy"), HttpStatusCode.InternalServerError);
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();
        var tabs = view.FindAll("[role='tab']").Count;

        view.Find("[data-testid='aih-policy-retry']").Click();

        view.WaitForAssertion(() => Assert.Equal(3, view.FindAll("[role='tab']").Count));
        Assert.Equal(0, tabs);
    }

    [Theory]
    [InlineData("", "rights")]
    [InlineData("#droits", "rights")]
    [InlineData("#acces", "access")]
    [InlineData("#activite", "activity")]
    public void AiPolicyView_WhenOpenedWithAFragment_ShouldSelectItsTab_AC2_1(string fragment, string expected)
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage(fragment);

        Assert.Multiple(
            () => Assert.Equal($"aih-policy-tab-{expected}", view.Find("[role='tab'][aria-selected='true']").Id),
            () => Assert.Equal($"aih-policy-panel-{expected}", Assert.Single(view.FindAll("[role='tabpanel']:not([hidden])")).Id));
    }

    [Fact]
    public void AiPolicyView_WhenSuspended_ShouldChangeTheStateAndTheNoticeWithoutTheSaveBar_AC1_3_AC1_4()
    {
        _fixture.Http.Answer("POST", AiTestData.TenantPath("/policy/suspend"), HttpStatusCode.OK, _policy with { SuspendedAt = AiTestData.Now });
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();
        var before = view.Find(".aih-state").TextContent;

        view.Find("[data-testid='aih-suspend']").Click();

        var notice = view.Find("[data-testid='aih-policy-suspended']");
        Assert.Multiple(
            () => Assert.Equal("policy.state.active", before),
            () => Assert.Equal("policy.state.suspended", view.Find(".aih-state").TextContent),
            () => Assert.Equal("policy.suspendedNotice|common.today|09:00", notice.TextContent),
            () => Assert.Equal("status", notice.GetAttribute("role")),
            () => Assert.Null(notice.Closest("[role='tabpanel']")),
            () => Assert.Single(view.FindAll("[data-testid='aih-resume']")),
            () => Assert.Empty(view.FindAll("[data-testid='aih-savebar'], [role='dialog']")));
    }

    [Fact]
    public void AiPolicyView_WhenRightsExist_ShouldShowOneRowEachInItsGroup_AC4_1_AC4_5_AC4_7()
    {
        _fixture.WithText("right.Bank.Validate", "Catégoriser").WithText("right.Bank.Validate.detail", "Valide");

        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();

        var rows = view.FindAll("[data-testid='aih-right']");
        Assert.Multiple(
            () => Assert.Equal(["policy.group.consult", "policy.group.validate"], view.FindAll("#aih-policy-panel-rights .aih-box-head h2").Select(title => title.TextContent)),
            () => Assert.Equal(["Bank · level.read", "Catégoriser", "Bank · level.transmit"], rows.Select(row => row.QuerySelector(".aih-right-name")!.TextContent)),
            () => Assert.Equal("Valide", Assert.Single(view.FindAll(".aih-right-main .aih-small")).TextContent),
            () => Assert.Equal(
                "policy.right.aria|policy.group.validate|Catégoriser|policy.col.confirm",
                rows[1].QuerySelector("[data-testid='aih-right-confirm']")!.GetAttribute("aria-label")));
    }

    [Fact]
    public void AiPolicyView_WhenAlwaysConfirmedLevel_ShouldLockTheConfirmation_AC4_3()
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();

        Assert.Multiple(
            () => Assert.Equal((true, true), Confirmation(view, "Bank.Validate")),
            () => Assert.Equal((false, true), Confirmation(view, "Bank.Transmit")),
            () => Assert.Equal((false, false), Confirmation(view, "Bank.Read")));

        view.Find("[data-right='Bank.Transmit'] [data-testid='aih-right-allowed']").Change(true);

        Assert.Equal((true, true), Confirmation(view, "Bank.Transmit"));
    }

    [Fact]
    public void AiPolicyView_WhenRightsAreShown_ShouldExplainTheRulesInTheHelp_AC5()
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();

        Assert.Multiple(
            () => Assert.Equal("policy.help.members.text", view.Find("[data-testid='aih-help-members'] p").TextContent),
            () => Assert.Equal("policy.help.confirmation.text", view.Find("[data-testid='aih-help-confirmation'] p").TextContent),
            () => Assert.Equal("policy.help.defaults.text", view.Find("[data-testid='aih-help-defaults'] p").TextContent));
    }

    [Fact]
    public void AiPolicyView_WhenAccessIsShown_ShouldListTheSwitchesAndTheReadOnlyConnections_AC6()
    {
        var view = _fixture.WithPolicyPage(_policy, [AiTestData.McpConnection("Claude"), AiTestData.McpConnection("Cursor", "Expired")]).RenderPolicyPage("#acces");

        var switches = view.FindAll("#aih-policy-panel-access [role='switch']");
        var mcp = view.Find("[data-testid='aih-allow-mcp']");
        Assert.Multiple(
            () => Assert.Equal(["aih-enabled", "aih-provider-Anthropic", "aih-provider-OpenAI", "aih-allow-mcp"], switches.Select(item => item.GetAttribute("data-testid"))),
            () => Assert.All(switches, item => Assert.NotNull(view.Find($"label[for='{item.Id}']"))),
            () => Assert.Equal([true, true, false, false], switches.Select(item => item.HasAttribute("checked"))),
            () => Assert.Equal("policy.mcp.warning", view.Find($"#{mcp.GetAttribute("aria-describedby")}").TextContent),
            () => Assert.Equal(2, view.FindAll("[data-testid='aih-mcp-row']").Count),
            () => Assert.DoesNotContain("Organisation", view.Find("[data-testid='aih-mcp-list']").TextContent),
            () => Assert.Empty(view.FindAll("[data-testid='aih-mcp-revoke']")));
    }

    [Fact]
    public void AiPolicyView_WhenTheLocalAssistantIsOffered_ShouldExplainIt_AC6_2()
    {
        _fixture.Http.Answer("GET", "/ai/providers", HttpStatusCode.OK, new[] { AiTestData.AnthropicInfo() with { Provider = AiWebFixture.LocalProvider } });

        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#acces");

        var local = view.Find($"[data-testid='aih-provider-{AiWebFixture.LocalProvider}']");
        Assert.Multiple(
            () => Assert.Equal("policy.local", view.Find($"label[for='{local.Id}']").TextContent),
            () => Assert.Equal("policy.localHelper", view.Find($"#{local.GetAttribute("aria-describedby")}").TextContent));
    }

    [Fact]
    public void AiPolicyView_WhenChangedThenTabSwitched_ShouldKeepTheChangeAndTheBar_AC2_2_AC3_1()
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#acces");
        var bars = view.FindAll("[data-testid='aih-savebar']").Count;

        view.Find("[data-testid='aih-provider-OpenAI']").Change(true);
        view.Find("#aih-policy-tab-activity").Click();

        Assert.Multiple(
            () => Assert.Equal(0, bars),
            () => Assert.Null(view.Find("[data-testid='aih-savebar']").Closest("[role='tabpanel']")),
            () => Assert.Equal("policy.dirty", view.Find("[data-testid='aih-policy-dirty'][role='status']").TextContent),
            () => Assert.True(view.Find("[data-testid='aih-provider-OpenAI']").HasAttribute("checked")));
    }

    [Fact]
    public void AiPolicyView_WhenCancelled_ShouldRemoveTheBarAndMoveTheFocusToTheTab_AC3_3_AC11_4()
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#acces");
        view.Find("[data-testid='aih-enabled']").Change(false);

        view.Find("[data-testid='aih-policy-cancel']").Click();

        Assert.Multiple(
            () => Assert.Empty(view.FindAll("[data-testid='aih-savebar']")),
            () => Assert.True(view.Find("[data-testid='aih-enabled']").HasAttribute("checked")),
            () => Assert.Equal("aih-policy-tab-access", _fixture.FocusedIds[^1]));
    }

    [Fact]
    public void AiPolicyView_WhenSaved_ShouldRemoveTheBarAndAnnounceIt_AC3_4()
    {
        _fixture.Http.Answer("PUT", AiTestData.TenantPath("/policy"), HttpStatusCode.OK, _policy with { Enabled = false });
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#acces");
        view.Find("[data-testid='aih-enabled']").Change(false);

        view.Find("[data-testid='aih-policy-save']").Click();

        Assert.Multiple(
            () => Assert.Empty(view.FindAll("[data-testid='aih-savebar']")),
            () => Assert.Equal("policy.saved", view.Find("[data-testid='aih-page-message'][role='status']").TextContent),
            () => Assert.Equal("policy.state.disabled", view.Find(".aih-state").TextContent));
    }

    [Fact]
    public void AiPolicyView_WhenTheSaveMeetsAConflict_ShouldOfferToReload_AC9_3()
    {
        _fixture.Http.Answer("PUT", AiTestData.TenantPath("/policy"), HttpStatusCode.Conflict);
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#acces");
        view.Find("[data-testid='aih-enabled']").Change(false);
        view.Find("[data-testid='aih-policy-save']").Click();
        var error = view.Find("[data-testid='aih-save-error'][role='alert']").TextContent;

        view.Find("[data-testid='aih-policy-reload']").Click();

        Assert.Multiple(
            () => Assert.Equal("policy.save.conflict", error),
            () => Assert.Empty(view.FindAll("[data-testid='aih-savebar']")),
            () => Assert.True(view.Find("[data-testid='aih-enabled']").HasAttribute("checked")));
    }

    [Fact]
    public void AiPolicyView_WhenTheTenantChanges_ShouldShowTheOtherTenantWithoutTheChanges_AC8_3()
    {
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage();
        view.Find("[data-right='Bank.Read'] [data-testid='aih-right-allowed']").Change(false);
        _fixture.Http.Answer("GET", $"/companies/{AiTestData.OtherTenant:D}/ai/policy", HttpStatusCode.OK, AiTestData.Policy(false, null, []));

        view.SetParametersAndRender(parameters => parameters.Add(p => p.TenantId, AiTestData.OtherTenant));

        view.WaitForAssertion(() => Assert.Equal("policy.state.disabled", view.Find(".aih-state").TextContent));
        Assert.Empty(view.FindAll("[data-testid='aih-savebar'], [data-testid='aih-right']"));
    }

    private static (bool Checked, bool Disabled) Confirmation(IRenderedComponent<AiPolicyView> view, string right)
    {
        var box = view.Find($"[data-right='{right}'] [data-testid='aih-right-confirm']");
        return (box.HasAttribute("checked"), box.HasAttribute("disabled"));
    }
}
