using Dif.Common.AiHarness.Contracts;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Actions;

public class AiActionReadTests
{
    private readonly AiActionsFixture _fixture = new();

    [Fact]
    public async Task GetAsync_WhenOwnAction_ShouldReturnRealStateAndStoredFindings_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.GetAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(AiNames.ActionStatuses.AwaitingConfirmation, result.Value.Status),
            () => Assert.Single(result.Value.Lines),
            () => Assert.Single(result.Value.Findings!),
            () => Assert.Equal("amount_mismatch", result.Value.Findings![0].Code),
            () => Assert.Single(result.Value.Checks!),
            () => Assert.True(result.Value.ExpiresAt is not null));
    }

    [Fact]
    public async Task GetAsync_WhenActionOfAnotherUser_ShouldReportNotFound_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().WithActionOfAnotherUser();

        // Act
        var result = await scenario.GetAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

    [Fact]
    public async Task ListPendingAsync_WhenCallerCanWrite_ShouldCountOwnPendingActionsWithFindings_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.ListPendingAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(1, result.Value.Count),
            () => Assert.Equal(scenario.ActionId, result.Value.Items[0].Id),
            () => Assert.Single(result.Value.Items[0].Findings),
            () => Assert.Equal("write_item", result.Value.Items[0].Capability));
    }

    [Fact]
    public async Task ListPendingAsync_WhenReadOnly_ShouldReturnZeroCount_AC7_c()
    {
        // Arrange
        var scenario = _fixture.Actions().WithReadOnlyRights();

        // Act
        var result = await scenario.ListPendingAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(0, result.Value.Count),
            () => Assert.Empty(result.Value.Items));
    }

    [Fact]
    public async Task ListPendingAsync_WhenImpersonating_ShouldReturnZeroCount_AC4_6()
    {
        // Arrange
        var scenario = _fixture.Actions().WithImpersonation();

        // Act
        var result = await scenario.ListPendingAsync();

        // Assert
        Assert.Equal(0, result.Value.Count);
    }

    [Fact]
    public async Task ListLogAsync_WhenNotAdministrator_ShouldRefuseAsForbidden_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions();

        // Act
        var result = await scenario.ListLogAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("Forbidden", result.Errors[0].Metadata["ErrorType"]));
    }

    [Fact]
    public async Task ListLogAsync_WhenAdministrator_ShouldReturnTenantActions_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().AsAdministrator();

        // Act
        var result = await scenario.ListLogAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(1, result.Value.TotalCount),
            () => Assert.Equal(scenario.ActionId, result.Value.Items[0].Id),
            () => Assert.Equal("ApiKey", result.Value.Items[0].AccessMode));
    }

    [Fact]
    public async Task ListLogAsync_WhenStatusUnknown_ShouldRefuseAsInvalid_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().AsAdministrator();

        // Act
        var result = await scenario.ListLogAsync(status: "Vanished");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]));
    }

    [Fact]
    public async Task ListLogAsync_WhenAccessModeIsMcp_ShouldFilterOutApiKeyActions_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Actions().AsAdministrator();

        // Act
        var result = await scenario.ListLogAsync(accessMode: "Mcp");

        // Assert
        Assert.Equal(0, result.Value.TotalCount);
    }
}
