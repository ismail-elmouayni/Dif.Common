using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Tests.Application.Actions;

public class AiActionRecheckTests
{
    private readonly AiActionsFixture _fixture = new();

    [Fact]
    public async Task RecheckAsync_WhenUncertainAndVerificationSucceeded_ShouldMoveToSucceeded_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithFailingExecution().WithVerification(AiVerificationState.Succeeded);
        await scenario.DecideAsync(approve: true);

        // Act
        var result = await scenario.RecheckAsync();

        // Assert
        Assert.Equal(AiNames.ActionStatuses.Succeeded, result.Value.Status);
    }

    [Fact]
    public async Task RecheckAsync_WhenVerificationFindsNothing_ShouldMoveToFailedAllowingNewConfirmation_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithFailingExecution().WithVerification(AiVerificationState.NotDone);
        await scenario.DecideAsync(approve: true);

        // Act
        var result = await scenario.RecheckAsync();

        // Assert
        Assert.Equal(AiNames.ActionStatuses.Failed, result.Value.Status);
    }

    [Fact]
    public async Task RecheckAsync_WhenVerificationInProgress_ShouldLeaveActionForAnotherCheck_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithFailingExecution().WithVerification(AiVerificationState.InProgress);
        await scenario.DecideAsync(approve: true);

        // Act
        var result = await scenario.RecheckAsync();

        // Assert
        Assert.Equal(AiNames.ActionStatuses.NeedsVerification, result.Value.Status);
    }

    [Fact]
    public async Task RecheckAsync_WhenActionIsNotUncertain_ShouldReturnStateWithoutVerifying_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.RecheckAsync();

        // Assert
        Assert.Equal(AiNames.ActionStatuses.AwaitingConfirmation, result.Value.Status);
    }
}
