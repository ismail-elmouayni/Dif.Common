using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiPolicy;

/// <summary>
/// The tenant policy: the two choices of a right and the always-confirmed levels, the changes compared with the saved policy, the save and its
/// conflict, suspend and resume beside unsaved changes, and the action log with its filters and the names of the members.
/// </summary>
public sealed class AiPolicyViewModelTests
{
    private const string _banking = AiPolicyFixture.Banking;

    private readonly AiPolicyFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenAdministrator_ShouldGroupTheRightsThatExist_AC4_1()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy()).LoadedAsync();

        Assert.Multiple(
            () => Assert.Equal([AiRightGroupKind.Consult, AiRightGroupKind.Validate], scenario.Policy.RightGroups.Select(group => group.Kind)),
            () => Assert.Equal(["Validate", "Transmit"], scenario.Policy.RightGroups[1].Rules.Select(rule => rule.Level)),
            () => Assert.Equal(["Anthropic"], scenario.Policy.AllowedProviders),
            () => Assert.Equal(AiAssistantState.Active, scenario.Policy.AssistantState),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Forbidden));
    }

    [Fact]
    public async Task LoadAsync_WhenNotAdministrator_ShouldFlagForbiddenWithoutLoadError()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicyForbidden().LoadedAsync();

        Assert.Multiple(
            () => Assert.True(scenario.Policy.Forbidden),
            () => Assert.Null(scenario.Policy.LoadError),
            () => Assert.False(scenario.Policy.Loading));
    }

    [Fact]
    public async Task LoadAsync_WhenUnreachable_ShouldReportUnavailable()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicyNoAnswer().LoadedAsync();

        Assert.Equal("policy.unavailable", scenario.Policy.LoadError);
    }

    [Fact]
    public async Task SetDecision_WhenAllowingAnAlwaysConfirmedLevel_ShouldBeRefused()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy()).LoadedAsync();

        scenario.Act(policy => policy.SetDecision(_banking, "Validate", "Allowed"));

        Assert.Multiple(
            () => Assert.Equal("RequireConfirmation", scenario.Policy.DecisionOf(_banking, "Validate")),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(AiPolicyViewModel.CanSetDecision("Transmit", "Allowed")));
    }

    [Theory]
    [InlineData("Read", "Allowed")]
    [InlineData("Notify", "RequireConfirmation")]
    [InlineData("Propose", "RequireConfirmation")]
    [InlineData("Prepare", "RequireConfirmation")]
    [InlineData("Validate", "RequireConfirmation")]
    [InlineData("Transmit", "RequireConfirmation")]
    public async Task SetAllowed_WhenARightWasForbidden_ShouldAskForAConfirmationExceptToRead_AC4_4(string level, string expected)
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiTestData.Policy(true, null, [], AiTestData.Rule(_banking, level, "Forbidden")))
            .LoadedAsync();

        scenario.Act(policy => policy.SetAllowed(_banking, level, allowed: true));

        Assert.Equal(expected, scenario.Policy.DecisionOf(_banking, level));
    }

    [Theory]
    [InlineData("Read", true, "RequireConfirmation")]
    [InlineData("Prepare", false, "Allowed")]
    public async Task SetAllowed_WhenForbiddenThenAllowedAgain_ShouldTakeBackThePreviousChoice_AC4_4(string level, bool confirm, string expected)
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiTestData.Policy(true, null, [], AiTestData.Rule(_banking, level, "Forbidden")))
            .LoadedAsync(policy => policy.SetAllowed(_banking, level, true), policy => policy.SetConfirmation(_banking, level, confirm));

        scenario.Act(policy => policy.SetAllowed(_banking, level, false));
        var forbidden = scenario.Policy.DecisionOf(_banking, level);
        scenario.Act(policy => policy.SetAllowed(_banking, level, true));

        Assert.Multiple(
            () => Assert.Equal("Forbidden", forbidden),
            () => Assert.Equal(expected, scenario.Policy.DecisionOf(_banking, level)));
    }

    [Theory]
    [InlineData("Validate", "RequireConfirmation")]
    [InlineData("Transmit", "Forbidden")]
    public async Task SetConfirmation_WhenTheLevelIsLockedOrForbidden_ShouldChangeNothing_AC4_3(string level, string expected)
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy()).LoadedAsync();

        scenario.Act(policy => policy.SetConfirmation(_banking, level, confirm: level == "Transmit"));

        Assert.Multiple(
            () => Assert.Equal(expected, scenario.Policy.DecisionOf(_banking, level)),
            () => Assert.False(scenario.Policy.CanChooseConfirmation(_banking, level)));
    }

    [Fact]
    public async Task IsDirty_WhenAChangeIsUndoneByHand_ShouldBeFalseAgain_AC3_2()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy())
            .LoadedAsync(policy => policy.SetAllowed(_banking, "Read", false), policy => policy.ToggleProvider("Anthropic", false));
        var dirty = scenario.Policy.IsDirty;

        scenario.Act(policy => policy.SetAllowed(_banking, "Read", true)).Act(policy => policy.ToggleProvider("Anthropic", true));

        Assert.Multiple(
            () => Assert.True(dirty),
            () => Assert.False(scenario.Policy.IsDirty));
    }

    [Fact]
    public async Task Cancel_WhenTheFormChanged_ShouldRestoreTheSavedValuesWithoutACall_AC3_3()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy())
            .LoadedAsync(policy => policy.Enabled = false, policy => policy.AllowExternalMcp = true, policy => policy.SetAllowed(_banking, "Read", false));
        var calls = scenario.Requests.Count;

        await scenario.ActAsync(policy => policy.CancelAsync());

        Assert.Multiple(
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.True(scenario.Policy.Enabled),
            () => Assert.False(scenario.Policy.AllowExternalMcp),
            () => Assert.Equal("Allowed", scenario.Policy.DecisionOf(_banking, "Read")),
            () => Assert.Equal(calls, scenario.Requests.Count));
    }

    [Fact]
    public async Task SaveAsync_WhenAccepted_ShouldSendTheWholePolicyAndReportIt_AC3_4_AC12_2()
    {
        // "Hidden" is a provider the platform no longer offers: the page does not show it, the save keeps it.
        var saved = AiPolicyFixture.DefaultPolicy() with { AllowedProviders = ["Anthropic", "Hidden"] };
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(saved)
            .WithSaveAnswer(HttpStatusCode.OK, saved with { Enabled = false })
            .LoadedAsync(policy => policy.Enabled = false);

        await scenario.ActAsync(policy => policy.SaveAsync());

        Assert.Multiple(
            () => Assert.False(scenario.Sent.Enabled),
            () => Assert.Equal(saved.AllowedProviders, scenario.Sent.AllowedProviders),
            () => Assert.Equal(saved.Rules, scenario.Sent.Rules),
            () => Assert.Equal(("policy.saved", false), scenario.Policy.Message),
            () => Assert.Equal(AiAssistantState.Disabled, scenario.Policy.AssistantState),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Busy));
    }

    [Fact]
    public async Task SaveAsync_WhenTheFormChangesWhileItRuns_ShouldKeepTheLaterChangeUnsaved_AC3_2()
    {
        var gate = new TaskCompletionSource();
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswerAfter(gate.Task, AiPolicyFixture.DefaultPolicy() with { Enabled = false })
            .LoadedAsync(policy => policy.Enabled = false);

        var save = scenario.Policy.SaveAsync();
        scenario.Act(policy => policy.AllowExternalMcp = true);
        gate.SetResult();
        await save;

        Assert.Multiple(
            () => Assert.True(scenario.Policy.IsDirty),
            () => Assert.True(scenario.Policy.AllowExternalMcp),
            () => Assert.False(scenario.Policy.Enabled));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "Droits invalides.", false)]
    [InlineData(HttpStatusCode.Conflict, "policy.save.conflict", true)]
    public async Task SaveAsync_WhenRefused_ShouldKeepTheChangesAndSayWhy_AC3_5_AC9_3(HttpStatusCode status, string expected, bool conflict)
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswer(status, new { message = "Droits invalides." })
            .LoadedAsync(policy => policy.Enabled = false);

        await scenario.ActAsync(policy => policy.SaveAsync());

        Assert.Multiple(
            () => Assert.Equal(expected, scenario.Policy.SaveError),
            () => Assert.Equal(conflict, scenario.Policy.HasConflict),
            () => Assert.True(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Enabled));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReloadAsync_WhenAfterAConflict_ShouldReadThePolicyAgainAndDropTheChanges_AC9_3(bool cancel)
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithPolicy(AiPolicyFixture.DefaultPolicy() with { AllowExternalMcpClients = true })
            .InConflictAsync();

        await scenario.ActAsync(policy => cancel ? policy.CancelAsync() : policy.ReloadAsync());

        Assert.Multiple(
            () => Assert.False(scenario.Policy.HasConflict),
            () => Assert.Null(scenario.Policy.SaveError),
            () => Assert.False(scenario.Policy.IsDirty),
            () => Assert.True(scenario.Policy.Enabled),
            () => Assert.True(scenario.Policy.AllowExternalMcp));
    }

    [Theory]
    [InlineData("suspend")]
    [InlineData("suspend refused")]
    [InlineData("undo by hand")]
    [InlineData("reload failed")]
    [InlineData("cancel failed")]
    public async Task HasConflict_WhenThePolicyWasNotReadAgain_ShouldStayAndRefuseTheSave_AC9_3(string then)
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithPolicyNoAnswer()
            .WithSuspendAnswer(
                then == "suspend" ? HttpStatusCode.OK : HttpStatusCode.InternalServerError,
                then == "suspend" ? AiPolicyFixture.DefaultPolicy(AiTestData.Now) : null)
            .InConflictAsync();
        var saves = scenario.Requests.Count(request => request.Method == "PUT");

        await scenario.ActAsync(policy => then switch
        {
            "undo by hand" => Task.FromResult(policy.Enabled = true),
            "reload failed" => policy.ReloadAsync(),
            "cancel failed" => policy.CancelAsync(),
            _ => policy.SuspendAsync(),
        });
        await scenario.ActAsync(policy => policy.SaveAsync());

        var readAgain = then is "reload failed" or "cancel failed";
        Assert.Multiple(
            () => Assert.True(scenario.Policy.HasConflict),
            () => Assert.Equal("policy.save.conflict", scenario.Policy.SaveError),
            () => Assert.Equal(readAgain ? "policy.unavailable" : null, scenario.Policy.ReloadError),
            () => Assert.True(scenario.Policy.NeedsAction),
            () => Assert.Equal(then != "undo by hand", scenario.Policy.IsDirty),
            () => Assert.Equal(saves, scenario.Requests.Count(request => request.Method == "PUT")));
    }

    [Fact]
    public async Task Message_WhenTheFormChangesAgain_ShouldDisappear()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSaveAnswer(HttpStatusCode.OK, AiPolicyFixture.DefaultPolicy() with { Enabled = false })
            .LoadedAsync(policy => policy.Enabled = false);
        await scenario.ActAsync(policy => policy.SaveAsync());

        scenario.Act(policy => policy.Enabled = true);

        Assert.Null(scenario.Policy.Message);
    }

    [Fact]
    public async Task SuspendAsync_WhenAlreadySuspended_ShouldDoNothing_AC1_3()
    {
        var scenario = await _fixture.CreatePolicy().WithPolicy(AiPolicyFixture.DefaultPolicy(AiTestData.Now)).LoadedAsync();
        var calls = scenario.Requests.Count;

        await scenario.ActAsync(policy => policy.SuspendAsync());

        Assert.Multiple(
            () => Assert.Equal(calls, scenario.Requests.Count),
            () => Assert.True(scenario.Policy.IsSuspended));
    }

    [Fact]
    public async Task SuspendAsync_WhenTheFormHasChanges_ShouldSuspendAndKeepThem_AC1_2_AC1_5()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithSuspendAnswer(HttpStatusCode.OK, AiPolicyFixture.DefaultPolicy(AiTestData.Now))
            .LoadedAsync(policy => policy.Enabled = false, policy => policy.SetAllowed(_banking, "Read", false));

        await scenario.ActAsync(policy => policy.SuspendAsync());

        Assert.Multiple(
            () => Assert.Equal(AiAssistantState.Suspended, scenario.Policy.AssistantState),
            () => Assert.Equal(AiTestData.Now, scenario.Policy.SuspendedAt),
            () => Assert.True(scenario.Policy.IsDirty),
            () => Assert.False(scenario.Policy.Enabled),
            () => Assert.Equal("Forbidden", scenario.Policy.DecisionOf(_banking, "Read")));
    }

    [Fact]
    public async Task ResumeAsync_WhenNoAnswer_ShouldKeepTheSuspensionAndReportStateUnavailable_AC9_5()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy(AiTestData.Now))
            .WithResumeNoAnswer()
            .LoadedAsync();

        await scenario.ActAsync(policy => policy.ResumeAsync());

        Assert.Multiple(
            () => Assert.True(scenario.Policy.IsSuspended),
            () => Assert.Equal(("policy.state.unavailable", true), scenario.Policy.Message));
    }

    [Fact]
    public async Task ChangeAuditPageAsync_WhenAnotherPageAsked_ShouldRequestIt_AC7_4()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(45)
            .LoadedAsync();
        await scenario.ActAsync(policy => policy.LoadAuditAsync());

        await scenario.ActAsync(policy => policy.ChangeAuditPageAsync(3));

        Assert.Multiple(
            () => Assert.Equal(3, scenario.Policy.AuditPage),
            () => Assert.Equal(3, scenario.Policy.AuditPageCount),
            () => Assert.Contains("page=3", scenario.Requests[^1].Query));
    }

    [Fact]
    public async Task ChangeAuditPageAsync_WhenThePageNoLongerExists_ShouldReturnToTheLastOne_AC7_4()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(25)
            .WithAudit(25, AiPolicyFixture.AuditRow())
            .LoadedAsync();

        await scenario.ActAsync(policy => policy.ChangeAuditPageAsync(3));

        Assert.Multiple(
            () => Assert.Equal(2, scenario.Policy.AuditPage),
            () => Assert.Contains("page=2", scenario.Requests[^1].Query),
            () => Assert.Single(scenario.Policy.AuditRows),
            () => Assert.False(scenario.Policy.AuditLoading));
    }

    [Fact]
    public async Task SetAuditModeAsync_WhenModeAndFindingsFilterSet_ShouldRequestTheFirstPageWithBothFilters_AC7_3()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(45)
            .LoadedAsync();
        await scenario.ActAsync(policy => policy.ChangeAuditPageAsync(3));

        await scenario.ActAsync(policy => policy.SetAuditModeAsync("Mcp"));
        await scenario.ActAsync(policy => policy.SetAuditFindingsOnlyAsync(true));

        Assert.Multiple(
            () => Assert.Contains("accessMode=Mcp", scenario.Requests[^1].Query),
            () => Assert.Contains("withFindings=true", scenario.Requests[^1].Query),
            () => Assert.Contains("page=1", scenario.Requests[^1].Query),
            () => Assert.Equal("Mcp", scenario.Policy.AuditMode));
    }

    [Fact]
    public async Task SetAuditModeAsync_WhenAnOlderAnswerComesLast_ShouldKeepTheLastRequest_AC7_3()
    {
        var gate = new TaskCompletionSource();
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAuditAfter(gate.Task, AiPolicyFixture.AuditRow())
            .WithAudit(0)
            .LoadedAsync();

        var first = scenario.Policy.LoadAuditAsync();
        await scenario.ActAsync(policy => policy.SetAuditModeAsync("Mcp"));
        gate.SetResult();
        await first;

        Assert.Multiple(
            () => Assert.Empty(scenario.Policy.AuditRows),
            () => Assert.False(scenario.Policy.AuditLoading));
    }

    [Fact]
    public async Task LoadAuditAsync_WhenLogUnreachable_ShouldReportTheAuditError_AC9_1()
    {
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAuditNoAnswer()
            .LoadedAsync();

        await scenario.ActAsync(policy => policy.LoadAuditAsync());

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.Policy.AuditError),
            () => Assert.Empty(scenario.Policy.AuditRows),
            () => Assert.Null(scenario.Policy.LoadError));
    }

    [Fact]
    public async Task MemberName_WhenTheHostGivesNames_ShouldReadThemOnceAndFallBackToTheIdentifier_AC8()
    {
        var (known, former) = (Guid.NewGuid(), Guid.NewGuid());
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(45, AiPolicyFixture.AuditRow(known))
            .WithMemberNames((known, "Camille Martin"))
            .LoadedAsync();

        await scenario.ActAsync(policy => policy.LoadAuditAsync());
        await scenario.ActAsync(policy => policy.ChangeAuditPageAsync(2));

        Assert.Multiple(
            () => Assert.Equal("Camille Martin", scenario.Policy.MemberName(known)),
            () => Assert.Equal(former.ToString()[..8], scenario.Policy.MemberName(former)),
            () => Assert.Equal(1, scenario.MemberNameReads));
    }

    [Fact]
    public async Task LoadAuditAsync_WhenTheNamesCannotBeRead_ShouldStillLoadTheLog_AC8_2()
    {
        var user = Guid.NewGuid();
        var scenario = await _fixture.CreatePolicy()
            .WithPolicy(AiPolicyFixture.DefaultPolicy())
            .WithAudit(1, AiPolicyFixture.AuditRow(user))
            .WithMemberNamesFailing()
            .LoadedAsync();

        await scenario.ActAsync(policy => policy.LoadAuditAsync());

        Assert.Multiple(
            () => Assert.Single(scenario.Policy.AuditRows),
            () => Assert.Null(scenario.Policy.AuditError),
            () => Assert.Equal(user.ToString()[..8], scenario.Policy.MemberName(user)));
    }
}
