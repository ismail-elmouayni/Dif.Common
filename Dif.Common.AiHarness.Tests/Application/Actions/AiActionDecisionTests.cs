using Dif.Common.AiHarness.Application.Actions;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Actions;

public class AiActionDecisionTests
{
    private readonly AiActionsFixture _fixture = new();

    [Fact]
    public async Task DecideAsync_WhenApproved_ShouldExecuteOnceAndSucceedWithSummary_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, result.Value.Status),
            () => Assert.Equal("Item written.", result.Value.ResultSummary),
            () => Assert.Equal(1, scenario.Executions),
            () => Assert.Single(result.Value.TargetIds));
    }

    [Fact]
    public async Task DecideAsync_WhenApprovedOutcome_ShouldBeAuditedOnce_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.write_item" && record.EntityId == scenario.ActionId.ToString()),
            () => Assert.Equal(1, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenDeclined_ShouldRefuseWithoutExecution_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.DecideAsync(approve: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.ActionStatuses.Refused, result.Value.Status),
            () => Assert.Equal("user_declined", result.Value.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenConfirmationExpired_ShouldRefuseAsExpired_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithExpiredConfirmation();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("expired", result.Value.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenDataChangedSinceConfirmation_ShouldRefuseAsDataChanged_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithChangedData();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.ActionStatuses.Refused, result.Value.Status),
            () => Assert.Equal("data_changed", result.Value.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenReviewFingerprintChanged_ShouldRefuseAsDataChanged_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithChangedReviewFingerprint();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("data_changed", result.Value.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenTransmitWithoutAttestation_ShouldRefuseAsInvalid_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithTransmitLevel();

        // Act
        var result = await scenario.DecideAsync(approve: true, attest: false);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenDecidedTwice_ShouldReturnStoredStateWithoutExecuting_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();
        await scenario.DecideAsync(approve: true);

        // Act
        var second = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, second.Value.Status),
            () => Assert.Equal(1, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenExecutionTimesOut_ShouldMarkNeedsVerificationAndNeverRetry_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithFailingExecution();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.ActionStatuses.NeedsVerification, result.Value.Status),
            () => Assert.Equal(1, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenActionOfAnotherUser_ShouldReportNotFound_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithActionOfAnotherUser();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenImpersonating_ShouldRefuseAndExecuteNothing_AC4_6()
    {
        // Arrange
        var scenario = _fixture.Actions().WithImpersonation();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenInputsUnreadableAtDecision_ShouldReturnRetryableUnavailableAndKeepAwaiting()
    {
        // Arrange
        var scenario = _fixture.Actions().WithInputsReadableAtDecision(false);

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(AiActionAccess.UnavailableErrorType, result.Errors[0].Metadata["ErrorType"]),
            () => Assert.Equal(AiActionStatus.AwaitingConfirmation, scenario.Action!.Status),
            () => Assert.Null(scenario.Action!.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenInputsReadableAgainAfterUnavailable_ShouldExecuteOnce()
    {
        // Arrange
        var scenario = _fixture.Actions().WithInputsReadableAtDecision(false);
        await scenario.DecideAsync(approve: true);

        // Act
        var result = await scenario.WithInputsReadableAtDecision(true).DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, result.Value.Status),
            () => Assert.Equal(1, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenInputsUnreadableAtConfirmationAndReadableLater_ShouldNotRefuseAsDataChanged()
    {
        // Arrange
        var scenario = _fixture.Actions().WithUnreadableInputs().WithInputsReadableAtDecision(true);

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.ActionStatuses.Succeeded, result.Value.Status),
            () => Assert.Equal(1, scenario.Executions));
    }

    [Fact]
    public async Task DecideAsync_WhenInputsUnreadableAtConfirmation_ShouldStoreNoBoundFingerprint()
    {
        // Arrange
        var scenario = _fixture.Actions().WithUnreadableInputs();

        // Act
        await scenario.DecideAsync(approve: false);

        // Assert
        Assert.DoesNotContain("fp-1", scenario.Action!.ReviewJson!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DecideAsync_WhenFingerprintBoundAndNotApplicableAtDecision_ShouldRefuseAsDataChanged()
    {
        // Arrange
        var scenario = _fixture.Actions().WithNotApplicableAtDecision();

        // Act
        var result = await scenario.DecideAsync(approve: true);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("data_changed", result.Value.ReasonCode),
            () => Assert.Equal(0, scenario.Executions));
    }
}
