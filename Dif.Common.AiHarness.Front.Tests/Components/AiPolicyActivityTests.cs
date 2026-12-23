using System.Net;
using AngleSharp.Dom;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The action log of the AI administration page: one line per action, its details, its filters and its empty and failed states.</summary>
public sealed class AiPolicyActivityTests : IDisposable
{
    private static readonly AiPolicyResponse _policy = AiTestData.Policy(true, null, ["Anthropic"], AiTestData.Rule("Bank", "Read", "Allowed"));

    private static readonly AiActionAuditResponse _action = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        AiTestData.ConversationId,
        "Anthropic",
        "claude-small",
        "categorize",
        "Validate",
        "RequireConfirmation",
        "AwaitingConfirmation",
        null,
        "Prélèvement",
        "Compte 626",
        AiTestData.Now.AddDays(-1),
        null,
        Findings: [new AiReviewItemDto("vat", "warning", "TVA absente", "server_check")]);

    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiActivityTab_WhenAnActionHasAFinding_ShouldShowWhoWhenHowAndTheReport_AC7_1_AC7_2()
    {
        _fixture.Host.MemberNames[_action.UserId] = "Camille Martin";

        var view = _fixture.WithPolicyPage(_policy, actions: [_action]).RenderPolicyPage("#activite");

        var row = view.Find("details[data-testid='aih-audit-row']");
        Assert.Multiple(
            () => Assert.Equal("categorize", row.QuerySelector("summary h3")!.TextContent),
            () => Assert.Equal("policy.audit.line|Camille Martin|common.yesterday|09:00", row.QuerySelector("summary p")!.TextContent),
            () => Assert.Equal("policy.audit.finding.one", row.QuerySelector("summary .aih-flag")!.TextContent),
            () => Assert.Equal("action.status.awaitingConfirmation", row.QuerySelector("summary .aih-state--warn")!.TextContent),
            () => Assert.Equal(
                ["Prélèvement", "Compte 626", "mcp.mode.apiKey", "policy.audit.line|Claude|claude-small", "policy.audit.ruleOf|decision.requireConfirmation|level.validate"],
                Values(row)),
            () => Assert.Contains("TVA absente", row.QuerySelector("[data-testid='aih-review']")!.TextContent));
    }

    [Fact]
    public void AiActivityTab_WhenAnExternalClientWasRefused_ShouldShowTheClientAndTheReason_AC7_2_AC8_2()
    {
        var refused = _action with { AccessMode = "Mcp", DeclaredClientName = "ChatGPT", Status = "Refused", ReasonCode = "expired", ResultSummary = null, Findings = null };
        _fixture.WithText("policy.audit.reason.expired", "La confirmation a expiré.");

        var view = _fixture.WithPolicyPage(_policy, actions: [refused]).RenderPolicyPage("#activite");

        var row = view.Find("details[data-testid='aih-audit-row']");
        Assert.Multiple(
            () => Assert.Contains(refused.UserId.ToString()[..8], row.QuerySelector("summary p")!.TextContent),
            () => Assert.Single(row.QuerySelectorAll("summary .aih-state--bad")),
            () => Assert.Empty(row.QuerySelectorAll(".aih-flag, [data-testid='aih-review']")),
            () => Assert.Equal(["Prélèvement", "La confirmation a expiré.", "mcp.mode.mcp", "ChatGPT"], Values(row).Take(4)));
    }

    [Fact]
    public void AiActivityTab_WhenTheReasonHasNoText_ShouldGiveItsCode()
    {
        var failed = _action with { Status = "Failed", ReasonCode = "from_a_newer_server", ResultSummary = null };

        var view = _fixture.WithPolicyPage(_policy, actions: [failed]).RenderPolicyPage("#activite");

        Assert.Equal("policy.audit.reason.other|from_a_newer_server", Values(view.Find("[data-testid='aih-audit-row']")).ElementAt(1));
    }

    [Fact]
    public void AiActivityTab_WhenShown_ShouldUseTheWholeWidthWithoutHelp_AC7_6()
    {
        var view = _fixture.WithPolicyPage(_policy, actions: [_action]).RenderPolicyPage("#activite");

        Assert.Multiple(
            () => Assert.Empty(view.FindAll("[role='tabpanel']:not([hidden]) :is(aside, .aih-cols)")),
            () => Assert.Equal(2, view.FindAll("[role='tabpanel'][hidden] aside").Count));
    }

    [Fact]
    public void AiActivityTab_WhenAPageLoads_ShouldKeepTheRowsAndIgnoreTheButtons_AC7_4_AC9_1()
    {
        var gate = new TaskCompletionSource();
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.OK, AiTestData.Paged(45, _action));
        _fixture.Http.AnswerAfter("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.OK, gate.Task, AiTestData.Paged(45, _action));
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#activite");

        view.Find("#aih-policy-panel-activity .aih-pagination button:last-child").Click();
        view.Find("#aih-policy-panel-activity .aih-pagination button:last-child").Click();

        var next = view.Find("#aih-policy-panel-activity .aih-pagination button:last-child");
        Assert.Multiple(
            () => Assert.Equal("true", view.Find(".aih-log").GetAttribute("aria-busy")),
            () => Assert.Equal("true", next.GetAttribute("aria-disabled")),
            () => Assert.False(next.HasAttribute("disabled")),
            () => Assert.Single(view.FindAll("[data-testid='aih-audit-row']")),
            () => Assert.Equal(2, _fixture.Http.RequestsTo("GET", AiTestData.TenantPath("/actions")).Count));

        gate.SetResult();
        view.WaitForAssertion(() => Assert.Empty(view.FindAll("#aih-policy-panel-activity .aih-pagination [aria-disabled]")));
    }

    [Fact]
    public void AiActivityTab_WhenTheTenantChanges_ShouldShowOnlyTheRowsAndNamesOfTheOther_AC8_3()
    {
        // The second action is of a member the first tenant knows and the other does not.
        _fixture.Host.MemberNames[_action.UserId] = "Camille Martin";
        var other = _action with { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Capability = "list_invoices" };
        _fixture.Host.OtherMemberNames[other.UserId] = "Nadia Benali";
        var view = _fixture.WithPolicyPage(_policy, actions: [_action]).RenderPolicyPage("#activite");
        var before = Lines(view);
        _fixture.Http.Answer("GET", $"/companies/{AiTestData.OtherTenant:D}/ai/policy", HttpStatusCode.OK, _policy);
        _fixture.Http.Answer("GET", $"/companies/{AiTestData.OtherTenant:D}/ai/actions", HttpStatusCode.OK, AiTestData.Paged(2, other, _action with { Id = Guid.NewGuid() }));

        view.SetParametersAndRender(parameters => parameters.Add(p => p.TenantId, AiTestData.OtherTenant));

        view.WaitForAssertion(() => Assert.Equal(2, view.FindAll("[data-testid='aih-audit-row']").Count));
        Assert.Multiple(
            () => Assert.Equal(["categorize: Camille Martin"], before),
            () => Assert.Equal(["list_invoices: Nadia Benali", $"categorize: {_action.UserId.ToString()[..8]}"], Lines(view)));
    }

    [Fact]
    public void AiActivityTab_WhenTheFilterMatchesNothing_ShouldSayItApartFromAnEmptyLog_AC7_3_AC7_5()
    {
        var view = _fixture.WithPolicyPage(_policy, actions: []).RenderPolicyPage("#activite");
        var empty = view.Find("[data-testid='aih-audit-empty']").TextContent.Trim();

        view.Find("[data-testid='aih-audit-mode-Mcp']").Change("Mcp");

        Assert.Multiple(
            () => Assert.Equal("policy.audit.empty", empty),
            () => Assert.Equal("policy.audit.filteredEmpty", view.Find("[data-testid='aih-audit-empty']").TextContent.Trim()),
            () => Assert.Contains("accessMode=Mcp", _fixture.Http.RequestsTo("GET", AiTestData.TenantPath("/actions"))[^1].Query));
    }

    [Fact]
    public void AiActivityTab_WhenTheLogCannotBeRead_ShouldOfferToRetryAndLeaveTheOtherTabs_AC9_1()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.InternalServerError);
        var view = _fixture.WithPolicyPage(_policy, actions: [_action]).RenderPolicyPage("#activite");
        var (error, rights) = (view.Find("[data-testid='aih-audit-error'] p").TextContent, view.FindAll("[data-testid='aih-right']").Count);

        view.Find("[data-testid='aih-audit-retry']").Click();

        Assert.Multiple(
            () => Assert.Equal("policy.audit.error", error),
            () => Assert.Equal(1, rights),
            () => Assert.Single(view.FindAll("[data-testid='aih-audit-row']")));
    }

    [Fact]
    public void AiActivityTab_WhenReset_ShouldRemoveEveryFilterAndHideTheButton_AC7_3()
    {
        var view = _fixture.WithPolicyPage(_policy, actions: [_action]).RenderPolicyPage("#activite");
        var before = view.FindAll("[data-testid='aih-audit-reset']").Count;
        view.Find("[data-testid='aih-audit-mode-Mcp']").Change("Mcp");
        view.Find("[data-testid='aih-audit-findings']").Change(true);

        view.Find("[data-testid='aih-audit-reset']").Click();

        var query = _fixture.Http.RequestsTo("GET", AiTestData.TenantPath("/actions"))[^1].Query;
        Assert.Multiple(
            () => Assert.Equal(0, before),
            () => Assert.DoesNotContain("accessMode", query),
            () => Assert.DoesNotContain("withFindings=true", query),
            () => Assert.Equal("policy.audit.count.one", view.Find("[data-testid='aih-audit-count']").TextContent),
            () => Assert.Empty(view.FindAll("[data-testid='aih-audit-reset']")));
    }

    [Fact]
    public void AiActivityTab_WhenTheLogHasPages_ShouldScrollTheRowsOnlyAndOpenThePageAsked_AC7_4_AC7_7()
    {
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions"), HttpStatusCode.OK, AiTestData.Paged(45, _action));
        var view = _fixture.WithPolicyPage(_policy).RenderPolicyPage("#activite");

        view.Find("#aih-policy-panel-activity .aih-page-button:nth-of-type(3)").Click();

        Assert.Multiple(
            () => Assert.Equal("0", view.Find(".aih-log-list").GetAttribute("tabindex")),
            () => Assert.Empty(view.FindAll(".aih-log-list :is(.aih-filters, .aih-pagination)")),
            () => Assert.Contains("page=2", _fixture.Http.RequestsTo("GET", AiTestData.TenantPath("/actions"))[^1].Query),
            () => Assert.Equal("common.range|21|40|45", view.Find(".aih-pagination-range").TextContent));
    }

    private static IEnumerable<string> Lines(IRenderedFragment view) => view.FindAll("[data-testid='aih-audit-row'] summary")
        .Select(row => $"{row.QuerySelector("h3")!.TextContent}: {row.QuerySelector("p")!.TextContent.Split('|')[1]}")
        .ToList();

    private static IEnumerable<string> Values(IElement row) => row.QuerySelectorAll("dd").Select(value => value.TextContent);
}
