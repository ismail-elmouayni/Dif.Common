using Dif.Common.AiHarness.Domain.Actions;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiActionRecordTests
{
    private readonly AiActionRecordFixture _fixture = new();

    [Fact]
    public void BeginExecution_WhenAllowedProposal_ShouldMoveToRunning()
    {
        // Arrange
        var action = _fixture.Action().WithDecision(AiPolicyDecision.Allowed).Propose();

        // Act
        var result = action.BeginExecution(AiActionRecordFixture.Now);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiActionStatus.Running, action.Status));
    }

    [Fact]
    public void BeginExecution_WhenProposalNeedsConfirmation_ShouldBeRefused_AC5_3()
    {
        // Arrange
        var action = _fixture.Action().WithDecision(AiPolicyDecision.RequireConfirmation).Propose();

        // Act
        var result = action.BeginExecution(AiActionRecordFixture.Now);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(AiActionStatus.Proposed, action.Status));
    }

    [Fact]
    public void BeginExecution_WhenConfirmedBeforeExpiry_ShouldRunAndRecordConfirmation_AC5_3()
    {
        // Arrange
        var action = _fixture.Action().WithDecision(AiPolicyDecision.RequireConfirmation).AwaitingConfirmation(AiActionRecordFixture.Now.AddMinutes(10));

        // Act
        var result = action.BeginExecution(AiActionRecordFixture.Now.AddMinutes(1));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiActionStatus.Running, action.Status),
            () => Assert.Equal(AiActionRecordFixture.Now.AddMinutes(1), action.ConfirmedAt));
    }

    [Fact]
    public void BeginExecution_WhenConfirmationExpired_ShouldFailAndStayAwaiting_AC5_3()
    {
        // Arrange
        var action = _fixture.Action().WithDecision(AiPolicyDecision.RequireConfirmation).AwaitingConfirmation(AiActionRecordFixture.Now.AddMinutes(10));

        // Act
        var result = action.BeginExecution(AiActionRecordFixture.Now.AddMinutes(11));

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(AiActionStatus.AwaitingConfirmation, action.Status));
    }

    [Fact]
    public void BeginExecution_WhenCalledTwice_ShouldRefuseSecondExecution_AC5_3()
    {
        // Arrange
        var action = _fixture.Action().WithDecision(AiPolicyDecision.Allowed).Propose();
        action.BeginExecution(AiActionRecordFixture.Now);

        // Act
        var second = action.BeginExecution(AiActionRecordFixture.Now);

        // Assert
        Assert.Multiple(
            () => Assert.True(second.IsFailed),
            () => Assert.Equal(AiActionStatus.Running, action.Status));
    }

    [Fact]
    public void Succeed_WhenNotRunning_ShouldBeRefused()
    {
        // Arrange
        var action = _fixture.Action().Propose();

        // Act
        var result = action.Succeed("done", []);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void RecordRefusal_WhenRunning_ShouldBeRefused()
    {
        // Arrange
        var action = _fixture.Action().Propose();
        action.BeginExecution(AiActionRecordFixture.Now);

        // Act
        var result = action.RecordRefusal("policy_denied");

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public void ResolveVerification_WhenExecutionEndedInDoubt_ShouldSettleAfterCheck()
    {
        // Arrange
        var action = _fixture.Action().Propose();
        action.BeginExecution(AiActionRecordFixture.Now);
        action.NeedVerification("timeout");

        // Act
        var result = action.ResolveVerification(true, "checked", []);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiActionStatus.Succeeded, action.Status));
    }

    [Fact]
    public void RequestConfirmation_WhenCalled_ShouldStoreReviewAndTargetReference_AC5_3()
    {
        // Arrange
        var action = _fixture.Action().Propose();
        var target = Guid.NewGuid();

        // Act
        action.RequestConfirmation("target-hash", "{}", AiActionRecordFixture.Now.AddMinutes(5), "{\"items\":[]}", target);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiActionStatus.AwaitingConfirmation, action.Status),
            () => Assert.Equal("target-hash", action.TargetStateHash),
            () => Assert.Equal("{\"items\":[]}", action.ReviewJson),
            () => Assert.Equal(target, action.TargetRefId));
    }

    [Fact]
    public void Propose_WhenExternalMcpProvider_ShouldDeriveMcpAccessModeAndBoundClientName_AC4_4()
    {
        // Arrange
        var name = new string('c', AiActionRecord.MaxDeclaredClientNameLength + 20);
        var action = _fixture.Action().WithProvider(AiProviderId.ExternalMcp).WithDeclaredClientName("  " + name).Propose();

        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(AiAccessMode.Mcp, action.AccessMode),
            () => Assert.Equal(AiActionRecord.MaxDeclaredClientNameLength, action.DeclaredClientName!.Length));
    }

    [Fact]
    public void Propose_WhenDeclaredClientNameBlank_ShouldStoreNoName()
    {
        // Arrange & Act
        var action = _fixture.Action().WithDeclaredClientName("   ").Propose();

        // Assert
        Assert.Multiple(
            () => Assert.Null(action.DeclaredClientName),
            () => Assert.Equal(AiAccessMode.ApiKey, action.AccessMode));
    }
}
