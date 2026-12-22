using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

public class McpConsentAndGrantTests
{
    private readonly McpFixture _fixture = new();

    [Fact]
    public async Task ConsentAsync_WhenClientKnown_ShouldListOnlyTenantsTheSubjectCanReach_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp();
        var client = await scenario.Server.RegisterClientAsync(new(_mcpFixtureClientName, ["https://client.example.test/cb"]), CancellationToken.None);
        scenario.Tenants.Add(McpFixture.Subject, Guid.NewGuid(), "Other Company", canAdministrate: false);

        // Act
        var result = await scenario.ConsentAsync(client);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(_mcpFixtureClientName, result.Value.ClientName),
            () => Assert.Equal(2, result.Value.Tenants.Count),
            () => Assert.All(result.Value.Tenants, tenant => Assert.Equal(AiServerTexts.Get("Consent.Role.Member"), tenant.Role)));
    }

    [Fact]
    public async Task ConsentAsync_WhenClientUnknown_ShouldReportNotFound_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.ConsentAsync("unknown-client");

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

    [Fact]
    public async Task GrantAsync_WhenMemberAndRegisteredClient_ShouldCreateOneConnectionAndAudit_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutConnection();
        var client = await scenario.Server.RegisterClientAsync(new(_mcpFixtureClientName, ["https://client.example.test/cb"]), CancellationToken.None);

        // Act
        var result = await scenario.GrantAsync(client, AiMcpScopes.Read, AiMcpScopes.Write);

        // Assert
        var stored = Assert.Single(scenario.Connections.Connections);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(result.Value.ConnectionId, stored.Id),
            () => Assert.Equal(2, stored.GrantedScopes.Count),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.mcp_connect"));
    }

    [Fact]
    public async Task GrantAsync_WhenAnotherConnectionForSameClient_ShouldReplaceItAndRevokeItsAuthorization_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutConnection();
        var client = await scenario.Server.RegisterClientAsync(new(_mcpFixtureClientName, ["https://client.example.test/cb"]), CancellationToken.None);
        var first = await scenario.GrantAsync(client);

        // Act
        var second = await scenario.GrantAsync(client);

        // Assert
        var previous = scenario.Connections.Connections.Single(connection => connection.Id == first.Value.ConnectionId);
        Assert.Multiple(
            () => Assert.True(second.IsSuccess),
            () => Assert.NotNull(previous.RevokedAt),
            () => Assert.Equal(AiMcpRevocationReason.User, previous.RevokedReason),
            () => Assert.Equal(2, scenario.Connections.Connections.Count),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.mcp_revoke"));
    }

    [Fact]
    public async Task GrantAsync_WhenScopesLackRead_ShouldRefuseAndRevokeCreatedAuthorization_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutConnection();
        var client = await scenario.Server.RegisterClientAsync(new(_mcpFixtureClientName, ["https://client.example.test/cb"]), CancellationToken.None);

        // Act
        var result = await scenario.GrantAsync(client, AiMcpScopes.Write);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Empty(scenario.Connections.Connections),
            () => Assert.Single(scenario.Server.RevokedAuthorizations));
    }

    [Fact]
    public async Task GrantAsync_WhenNotActiveMember_ShouldReportNotFound_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutMembership().WithoutConnection();
        var client = await scenario.Server.RegisterClientAsync(new(_mcpFixtureClientName, ["https://client.example.test/cb"]), CancellationToken.None);

        // Act
        var result = await scenario.GrantAsync(client);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.Empty(scenario.Connections.Connections));
    }

    [Fact]
    public async Task GrantAsync_WhenClientUnknown_ShouldRefuseAsValidation_AC4_2()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.GrantAsync("unknown-client");

        // Assert
        Assert.True(result.IsFailed);
    }

    private const string _mcpFixtureClientName = "Client One";
}
