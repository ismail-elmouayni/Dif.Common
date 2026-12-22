using System.Net;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiConfirmation;

/// <summary>The confirmation of one action: the attestation gate, the decision and its failures, the recheck, and the reason texts.</summary>
public sealed class AiConfirmationViewModelTests
{
    private readonly AiConfirmationFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenAwaitingConfirmation_ShouldNeedTheAttestationBeforeDeciding()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithText("capability.get_company", "Société")
            .WithAction(AiTestData.Action());

        await scenario.LoadAsync();
        var blocked = scenario.Confirmation.CanDecide;
        scenario.Act(confirmation => confirmation.SetAttested(true));

        Assert.Multiple(
            () => Assert.Equal("confirm.title|Société", scenario.Confirmation.Title),
            () => Assert.Equal("confirm.status.awaitingConfirmation", scenario.Confirmation.StatusText),
            () => Assert.False(blocked),
            () => Assert.True(scenario.Confirmation.CanDecide),
            () => Assert.False(scenario.Confirmation.LoadFailed));
    }

    [Fact]
    public async Task LoadAsync_WhenActionNotFound_ShouldFlagLoadFailedWithoutSummary()
    {
        var scenario = _fixture.CreateConfirmation().WithActionNotFound();

        await scenario.LoadAsync();

        Assert.Multiple(
            () => Assert.True(scenario.Confirmation.LoadFailed),
            () => Assert.Null(scenario.Confirmation.Action),
            () => Assert.Equal(string.Empty, scenario.Confirmation.Title));
    }

    [Fact]
    public async Task ApproveAsync_WhenAccepted_ShouldSendTheAttestationShowTheResultAndNotifyTheHost()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action())
            .WithDecisionAnswer(HttpStatusCode.OK, AiTestData.Action("Succeeded"));
        await scenario.LoadAsync();
        scenario.Act(confirmation => confirmation.SetAttested(true));

        await scenario.ActAsync(confirmation => confirmation.ApproveAsync());

        Assert.Multiple(
            () => Assert.Contains("\"attestAccuracy\":true", scenario.Requests.Single(request => request.Method == "POST" && request.Path.EndsWith("/decision", StringComparison.Ordinal)).Body!),
            () => Assert.Equal("Succeeded", scenario.Confirmation.Action!.Status),
            () => Assert.Equal("confirm.status.succeeded", scenario.Confirmation.StatusText),
            () => Assert.Equal(1, scenario.DecisionAttempts),
            () => Assert.False(scenario.Confirmation.Busy));
    }

    [Fact]
    public async Task RefuseAsync_WhenNoAnswer_ShouldReadTheRealStateBackAndNotReportSuccess()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action())
            .WithAction(AiTestData.Action())
            .WithDecisionNoAnswer();
        await scenario.LoadAsync();

        await scenario.ActAsync(confirmation => confirmation.RefuseAsync());

        Assert.Multiple(
            () => Assert.Equal("confirm.error.noAnswer", scenario.Confirmation.Error),
            () => Assert.Equal("AwaitingConfirmation", scenario.Confirmation.Action!.Status),
            () => Assert.Equal(1, scenario.DecisionAttempts));
    }

    [Fact]
    public async Task ApproveAsync_WhenVersionConflict_ShouldReportTheDataChanged()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action(requiresAttestation: false))
            .WithDecisionAnswer(HttpStatusCode.Conflict, new { message = "Changé." });
        await scenario.LoadAsync();

        await scenario.ActAsync(confirmation => confirmation.ApproveAsync());

        Assert.Equal("confirm.reason.data_changed", scenario.Confirmation.Error);
    }

    [Fact]
    public async Task ApproveAsync_WhenForbidden_ShouldReportTheActionIsNoLongerAllowed()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action(requiresAttestation: false))
            .WithDecisionAnswer(HttpStatusCode.Forbidden);
        await scenario.LoadAsync();

        await scenario.ActAsync(confirmation => confirmation.ApproveAsync());

        Assert.Equal("confirm.error.forbidden", scenario.Confirmation.Error);
    }

    [Fact]
    public async Task RecheckAsync_WhenAnswered_ShouldShowTheNewState()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action())
            .WithRecheckAnswer(HttpStatusCode.OK, AiTestData.Action("NeedsVerification"));
        await scenario.LoadAsync();

        await scenario.ActAsync(confirmation => confirmation.RecheckAsync());

        Assert.Multiple(
            () => Assert.Equal("confirm.status.needsVerification", scenario.Confirmation.StatusText),
            () => Assert.Null(scenario.Confirmation.Error),
            () => Assert.Equal(0, scenario.DecisionAttempts));
    }

    [Fact]
    public async Task RecheckAsync_WhenNoAnswer_ShouldReportTheRecheckError()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithAction(AiTestData.Action())
            .WithRecheckNoAnswer();
        await scenario.LoadAsync();

        await scenario.ActAsync(confirmation => confirmation.RecheckAsync());

        Assert.Equal("confirm.error.recheck", scenario.Confirmation.Error);
    }

    [Fact]
    public async Task ReasonText_WhenActionExpired_ShouldLabelTheReason()
    {
        var scenario = _fixture.CreateConfirmation()
            .WithText("confirm.reason.expired", "La confirmation a expiré.")
            .WithAction(AiTestData.Action("Refused", requiresAttestation: false, reason: "expired"));

        await scenario.LoadAsync();

        Assert.Equal("La confirmation a expiré.", scenario.Confirmation.ReasonText);
    }
}
