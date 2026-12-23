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

    private static IEnumerable<string> Values(IElement row) => row.QuerySelectorAll("dd").Select(value => value.TextContent);
}
