using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

public class McpToolsAndCallTests
{
    private readonly McpFixture _fixture = new();

    [Fact]
    public async Task ListToolsAsync_WhenGatesOpenAndWriteScope_ShouldOfferReadAndWriteTools_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.ListToolsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains(result.Value, tool => tool.Name == "list_items"),
            () => Assert.Contains(result.Value, tool => tool.Name == "write_item"));
    }

    [Fact]
    public async Task ListToolsAsync_WhenReadScopeOnly_ShouldHideWriteTools_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithReadScopeOnly();

        // Act
        var result = await scenario.ListToolsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Contains(result.Value, tool => tool.Name == "list_items"),
            () => Assert.DoesNotContain(result.Value, tool => tool.Name == "write_item"));
    }

    [Fact]
    public async Task ListToolsAsync_WhenGatesClosed_ShouldOfferOnlyInformationTool_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithGatesClosed().WithInformationTool();

        // Act
        var result = await scenario.ListToolsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Single(result.Value),
            () => Assert.Equal("list_unavailable_capabilities", result.Value[0].Name));
    }

    [Fact]
    public async Task UnavailableAsync_WhenReadScopeOnly_ShouldExplainScopeAndPolicyReasons_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithReadScopeOnly();

        // Act
        var result = await scenario.UnavailableAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Contains(result.Value, refusal => refusal.Code == McpRefusalCodes.MemberRightMissing && refusal.Capability.Name == "write_item"),
            () => Assert.DoesNotContain(result.Value, refusal => refusal.Capability.Name == "list_items"));
    }

    [Fact]
    public async Task CallAsync_WhenReadTool_ShouldRunThroughExecutorAndReturnResult_AC4_3()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.CallAsync("list_items", "{\"label\":\"x\"}");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.False(result.Value.IsError),
            () => Assert.NotNull(result.Value.ResultJson),
            () => Assert.Equal(1, scenario.Executions),
            () => Assert.Equal(1, scenario.UnitOfWorkSaves));
    }

    [Fact]
    public async Task CallAsync_WhenWriteTool_ShouldReturnConfirmationRequiredWithoutExecuting_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.CallAsync("write_item", "{\"label\":\"x\"}");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Value.IsError),
            () => Assert.Equal(McpRefusalCodes.ConfirmationRequired, result.Value.Refusal!.Code),
            () => Assert.NotNull(result.Value.Refusal!.PendingActionId),
            () => Assert.NotNull(result.Value.Refusal!.ConfirmationUrl),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenConnectionRevoked_ShouldRefuseBeforeExecution_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRevokedConnection();

        // Act
        var result = await scenario.CallAsync("list_items");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Value.IsError),
            () => Assert.Equal(McpRefusalCodes.ConnectionRevoked, result.Value.Refusal!.Code),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenConnectionExpired_ShouldRefuseAsConnectionRevoked_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithExpiredConnection();

        // Act
        var result = await scenario.CallAsync("list_items");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.ConnectionRevoked, result.Value.Refusal!.Code),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenMemberRemovedFromTenant_ShouldRefuseAsTenantAccessLostAndAudit_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutMembership();

        // Act
        var result = await scenario.CallAsync("list_items");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.TenantAccessLost, result.Value.Refusal!.Code),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.mcp_tenant_access_lost"),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenConnectionRevokedByMemberRemoval_ShouldRefuseAsTenantAccessLost_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithConnectionRevokedByMemberRemoval();

        // Act
        var result = await scenario.CallAsync("list_items");

        // Assert
        Assert.Equal(McpRefusalCodes.TenantAccessLost, result.Value.Refusal!.Code);
    }

    [Fact]
    public async Task CallAsync_WhenRateLimited_ShouldRefuseWithRetryDelayAndNotExecute_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRateLimit(TimeSpan.FromSeconds(5));

        // Act
        var result = await scenario.CallAsync("list_items");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.RateLimited, result.Value.Refusal!.Code),
            () => Assert.Equal(5, result.Value.Refusal!.RetryAfterSeconds),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenUnknownTool_ShouldRefuseAsUnknownCapability_AC2_4()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.CallAsync("drop_everything");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Value.IsError),
            () => Assert.Equal(McpRefusalCodes.UnknownCapability, result.Value.Refusal!.Code),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task CallAsync_WhenToolCannotBeRun_ShouldNeverExposeInternalReason_AC4_3()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithReadScopeOnly();

        // Act
        var result = await scenario.CallAsync("write_item", "{\"label\":\"x\"}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.MemberRightMissing, result.Value.Refusal!.Code),
            () => Assert.DoesNotContain("scope_missing", result.Value.Refusal!.Message, StringComparison.Ordinal),
            () => Assert.Equal(0, scenario.Executions));
    }
}
