using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

public class McpConnectionManagementTests
{
    private readonly McpFixture _fixture = new();

    [Fact]
    public async Task ListConnectionsAsync_WhenActiveConnection_ShouldReportConnectedWithoutToken_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.ListConnectionsAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(1, result.Value.TotalCount),
            () => Assert.Equal(AiNames.McpConnectionStates.Connected, result.Value.Items[0].State),
            () => Assert.Equal("Client One", result.Value.Items[0].ClientName));
    }

    [Fact]
    public async Task ListConnectionsAsync_WhenRevoked_ShouldReportRevoked_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRevokedConnection();

        // Act
        var result = await scenario.ListConnectionsAsync();

        // Assert
        Assert.Equal(AiNames.McpConnectionStates.Revoked, result.Value.Items[0].State);
    }

    [Fact]
    public async Task ListConnectionsAsync_WhenTenantListedByMember_ShouldRefuseAsForbidden_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.ListConnectionsAsync(scenario.TenantId);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("Forbidden", result.Errors[0].Metadata["ErrorType"]));
    }

    [Fact]
    public async Task ListConnectionsAsync_WhenTenantListedByAdministrator_ShouldReturnTenantConnections_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().AsAdministrator();

        // Act
        var result = await scenario.ListConnectionsAsync(scenario.TenantId);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(1, result.Value.TotalCount));
    }

    [Fact]
    public async Task RevokeAsync_WhenOwnConnection_ShouldRevokeAuthorizationAndAuditOnce_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var first = await scenario.RevokeAsync();
        var second = await scenario.RevokeAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(first.IsSuccess),
            () => Assert.True(second.IsSuccess),
            () => Assert.NotNull(scenario.Connection!.RevokedAt),
            () => Assert.Single(scenario.Server.RevokedAuthorizations),
            () => Assert.Single(scenario.Audit.Records, record => record.Action == "ai.mcp_revoke"));
    }

    [Fact]
    public async Task RevokeAsync_WhenAnotherUsersConnection_ShouldReportNotFound_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.RevokeAsync(Guid.NewGuid());

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

}
