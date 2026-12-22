using Dif.Common.AiHarness.Application.Execution;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Domain.Enums;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiToolExecutorTests
{
    private readonly AiToolExecutorFixture _fixture = new();

    [Fact]
    public async Task ExecuteAsync_WhenReadAllowed_ShouldCompleteAndAudit_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities();

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{\"label\":\"a\"}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("completed", result.Status),
            () => Assert.Equal(AiActionStatus.Succeeded, result.Action!.Status),
            () => Assert.Equal(1, scenario.Executions),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.list_items"));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTenantArgumentSupplied_ShouldUseHostTenantOnly_AC2_4()
    {
        // Arrange
        var other = Guid.NewGuid();
        var scenario = _fixture.Execution().WithDefaultCapabilities();

        // Act
        var result = await scenario.ExecuteAsync("list_items", $"{{\"label\":\"a\",\"tenantId\":\"{other}\"}}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("completed", result.Status),
            () => Assert.Contains(scenario.TenantId.ToString(), result.ResultJson, StringComparison.OrdinalIgnoreCase),
            () => Assert.DoesNotContain(other.ToString(), result.ResultJson, StringComparison.OrdinalIgnoreCase),
            () => Assert.Equal(scenario.TenantId, result.Action!.TenantId));
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoTenantEstablished_ShouldRefuseWithStableCode_AC2_4()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities().WithoutTenant();

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("refused", result.Status),
            () => Assert.Contains("\"reason\":\"company_not_established\"", result.ResultJson),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task ExecuteAsync_WhenAiDisabled_ShouldRefuseAndNotExecute_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities().WithAiDisabled();

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("refused", result.Status),
            () => Assert.Contains("\"reason\":\"ai_disabled\"", result.ResultJson),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task ExecuteAsync_WhenProviderNotAllowed_ShouldRefuse_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities().WithProviderNotAllowed();

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Contains("\"reason\":\"provider_not_allowed\"", result.ResultJson);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoConnection_ShouldRefuseConnectionInactive_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities().WithoutConnection();

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Contains("\"reason\":\"connection_inactive\"", result.ResultJson);
    }

    [Fact]
    public async Task ExecuteAsync_WhenMemberLacksRight_ShouldRefuseInsufficientRight_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Execution()
            .WithDefaultCapabilities()
            .WithRights(new AiMemberRights(CanRead: false, CanWrite: false, IsImpersonating: false));

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Multiple(
            () => Assert.Contains("\"reason\":\"insufficient_right\"", result.ResultJson),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task ExecuteAsync_WhenImpersonating_ShouldRefuseBeforeAnyRule_AC5()
    {
        // Arrange
        var scenario = _fixture.Execution()
            .WithDefaultCapabilities()
            .WithRights(new AiMemberRights(CanRead: true, CanWrite: true, IsImpersonating: true));

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}");

        // Assert
        Assert.Contains("\"reason\":\"impersonation\"", result.ResultJson);
    }

    [Fact]
    public async Task ExecuteAsync_WhenValidateCapability_ShouldAwaitConfirmationWithoutExecuting_AC5_3()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities();

        // Act
        var result = await scenario.ExecuteAsync("write_item", "{\"label\":\"a\"}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("awaiting_confirmation", result.Status),
            () => Assert.Equal(AiActionStatus.AwaitingConfirmation, result.Action!.Status),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task ExecuteAsync_WhenUnknownCapability_ShouldRefuseWithUnknownCode_AC5_1()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities();

        // Act
        var result = await scenario.ExecuteAsync("delete_everything", "{}");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("refused", result.Status),
            () => Assert.Contains("\"reason\":\"unknown_capability\"", result.ResultJson),
            () => Assert.Equal("ai.unknown_capability", scenario.Audit.Records.Single().Action));
    }

    [Fact]
    public async Task ExecuteAsync_WhenRequiredArgumentMissing_ShouldRefuseWithMissingArgumentCode_AC5_1()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities();

        // Act
        var result = await scenario.ExecuteAsync("write_item", "{}");

        // Assert
        Assert.Multiple(
            () => Assert.Contains("\"code\":\"missing_argument\"", result.ResultJson),
            () => Assert.Contains("\"reason\":\"invalid_arguments\"", result.ResultJson),
            () => Assert.Equal(0, scenario.Executions));
    }

    [Fact]
    public async Task ExecuteAsync_WhenCallLimitReached_ShouldRefuseTurn_AC2_2()
    {
        // Arrange
        var scenario = _fixture.Execution().WithDefaultCapabilities().WithCallLimit(2);

        // Act
        var result = await scenario.ExecuteAsync("list_items", "{}", callsBeforeThisOne: 2);

        // Assert
        Assert.Contains("\"reason\":\"tool_call_limit\"", result.ResultJson);
    }
}
