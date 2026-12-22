using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiPolicy;

/// <summary>The tenant policy form: the grid rules, the always-confirmed levels, the dirty state, the save and its conflict, suspension, and the action log.</summary>
public sealed class AiPolicyViewModelTests
{
    private readonly AiPolicyFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenAdministrator_ShouldExposeRulesProvidersAndFirstAuditPage()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(1, AiPolicyFixture.AuditRow());

        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal(new[] { AiPolicyFixture.Banking }, scenario.Policy.Families.ToArray()),
            () => Assert.Equal(new[] { "Read", "Validate", "Transmit" }, scenario.Policy.VisibleLevels.ToArray()),
            () => Assert.Equal("Allowed", scenario.Policy.DecisionOf(AiPolicyFixture.Banking, "Read")),
            () => Assert.Equal(new[] { "Anthropic" }, scenario.Policy.AllowedProviders.ToArray()),
            () => Assert.Single(scenario.Policy.AuditRows),
            () => Assert.Equal(1, scenario.Policy.AuditPageCount),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Forbidden));
    }

    [Fact]
    public async Task LoadAsync_WhenNotAdministrator_ShouldFlagForbiddenWithoutLoadError()
    {
        var scenario = _fixture.CreatePolicy().WithPolicyForbidden();

        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.True(scenario.Policy.Forbidden),
            () => Assert.Null(scenario.Policy.LoadError),
            () => Assert.False(scenario.Policy.Loading));
    }

    [Fact]
    public async Task LoadAsync_WhenUnreachable_ShouldReportUnavailable()
    {
        var scenario = _fixture.CreatePolicy().WithPolicyNoAnswer();

        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        Assert.Equal("policy.unavailable", scenario.Policy.LoadError);
    }

    [Fact]
    public async Task SetDecision_WhenAllowingAnAlwaysConfirmedLevel_ShouldBeRefused()
    {
        var scenario = _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy());
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        scenario.Act(policy => policy.SetDecision(AiPolicyFixture.Banking, "Validate", "Allowed"));

        Assert.Multiple(
            () => Assert.Equal("RequireConfirmation", scenario.Policy.DecisionOf(AiPolicyFixture.Banking, "Validate")),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(AiPolicyViewModel.CanSetDecision("Transmit", "Allowed")));
    }

    [Fact]
    public async Task SetDecision_WhenChangedAndChangedBack_ShouldBeDirtyUntilTheSavedValueIsRestored()
    {
        var scenario = _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy());
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        scenario.Act(policy => policy.SetDecision(AiPolicyFixture.Banking, "Read", "Forbidden"));
        var dirty = scenario.Policy.IsDirty;
        scenario.Act(policy => policy.SetDecision(AiPolicyFixture.Banking, "Read", "Allowed"));

        Assert.Multiple(
            () => Assert.True(dirty),
            () => Assert.False(scenario.Policy.IsDirty));
    }

    [Fact]
    public async Task ToggleProvider_WhenDisallowed_ShouldRemoveItAndBeDirty()
    {
        var scenario = _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy());
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        scenario.Act(policy => policy.ToggleProvider("Anthropic", allowed: false));

        Assert.Multiple(
            () => Assert.Empty(scenario.Policy.AllowedProviders),
            () => Assert.True(scenario.Policy.IsDirty));
    }

    [Fact]
    public async Task SaveAsync_WhenAccepted_ShouldSendTheFormApplyTheSavedPolicyAndReportIt()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswer(HttpStatusCode.OK, AiPolicyFixture.DefaultPolicy());
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));
        scenario.Act(policy => policy.Enabled = false);

        await scenario.ActAsync(policy => policy.SaveAsync());

        Assert.Multiple(
            () => Assert.Contains("\"enabled\":false", scenario.Requests.Single(request => request.Method == "PUT").Body!),
            () => Assert.Equal(("policy.saved", false), scenario.Policy.Message),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Busy));
    }

    [Fact]
    public async Task SaveAsync_WhenVersionConflict_ShouldReportTheConflictAsAnError()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswer(HttpStatusCode.Conflict, new { message = "Changé." });
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));
        scenario.Act(policy => policy.Enabled = false);

        await scenario.ActAsync(policy => policy.SaveAsync());

        Assert.Equal(("policy.save.conflict", true), scenario.Policy.Message);
    }

    [Fact]
    public async Task SaveAsync_WhenRejected_ShouldShowTheServerMessage()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswer(HttpStatusCode.BadRequest, new { message = "Droits invalides." });
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        await scenario.ActAsync(policy => policy.SaveAsync());

        Assert.Equal(("Droits invalides.", true), scenario.Policy.Message);
    }

    [Fact]
    public async Task SuspendAsync_WhenAccepted_ShouldFlagSuspendedAndReportIt()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSuspendAnswer(HttpStatusCode.OK, AiPolicyFixture.DefaultPolicy(AiTestData.Now));
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        await scenario.ActAsync(policy => policy.SuspendAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Policy.IsSuspended),
            () => Assert.Equal(("policy.suspended", false), scenario.Policy.Message));
    }

    [Fact]
    public async Task ResumeAsync_WhenNoAnswer_ShouldKeepTheSuspensionAndReportStateUnavailable()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy(AiTestData.Now))
            .WithResumeNoAnswer();
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        await scenario.ActAsync(policy => policy.ResumeAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Policy.IsSuspended),
            () => Assert.Equal(("policy.state.unavailable", true), scenario.Policy.Message));
    }

    [Fact]
    public async Task ChangeAuditPageAsync_WhenAnotherPageAsked_ShouldRequestIt()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(45);
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        await scenario.ActAsync(policy => policy.ChangeAuditPageAsync(3));

        Assert.Multiple(
            () => Assert.Equal(3, scenario.Policy.AuditPage),
            () => Assert.Equal(3, scenario.Policy.AuditPageCount),
            () => Assert.Contains("page=3", scenario.Requests[^1].Query));
    }

    [Fact]
    public async Task SetAuditModeAsync_WhenModeAndFindingsFilterSet_ShouldRequestTheFirstPageWithBothFilters()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(0);
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        await scenario.ActAsync(policy => policy.SetAuditModeAsync("Mcp"));
        await scenario.ActAsync(policy => policy.SetAuditFindingsOnlyAsync(true));

        Assert.Multiple(
            () => Assert.Contains("accessMode=Mcp", scenario.Requests[^1].Query),
            () => Assert.Contains("withFindings=true", scenario.Requests[^1].Query),
            () => Assert.Contains("page=1", scenario.Requests[^1].Query),
            () => Assert.Equal("Mcp", scenario.Policy.AuditMode));
    }

    [Fact]
    public async Task SetAuditModeAsync_WhenLogUnreachable_ShouldReportTheAuditError()
    {
        var scenario = _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAuditNoAnswer();
        await scenario.ActAsync(policy => policy.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.Policy.AuditError),
            () => Assert.Empty(scenario.Policy.AuditRows));
    }
}
