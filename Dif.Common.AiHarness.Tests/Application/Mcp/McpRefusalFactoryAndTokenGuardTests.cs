using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Mcp;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.AiHarness.Testing.Host;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

public class McpRefusalFactoryAndTokenGuardTests
{
    private readonly McpFixture _fixture = new();
    private readonly McpToolRefusalFactory _factory = new(new FakeAiScreenUrls());

    [Fact]
    public void Create_WhenMcpNotAllowed_ShouldNameOwnerAndPolicyLink_AC4_3()
    {
        // Act
        var refusal = _factory.Create("mcp_not_allowed", "list_items", null, null, Guid.Empty);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.PolicyDenied, refusal.Code),
            () => Assert.Equal(McpWhoCanGrant.TenantOwner, refusal.WhoCanGrant),
            () => Assert.Contains("/ai-policy", refusal.Link, StringComparison.Ordinal));
    }

    [Fact]
    public void Create_WhenMemberRightMissing_ShouldNameAdministratorAndMembersLink_AC4_3()
    {
        // Act
        var refusal = _factory.Create("insufficient_right", "write_item", new AiCapabilityFamily("Writing"), AiEffectLevel.Validate, Guid.Empty);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.MemberRightMissing, refusal.Code),
            () => Assert.Equal(McpWhoCanGrant.TenantAdministrator, refusal.WhoCanGrant),
            () => Assert.Equal("Validate", refusal.Capability.EffectLevel),
            () => Assert.Contains("/members", refusal.Link, StringComparison.Ordinal));
    }

    [Fact]
    public void Create_WhenAwaitingConfirmation_ShouldCarryPendingActionAndConfirmationUrl_AC5_3()
    {
        // Arrange
        var actionId = Guid.NewGuid();

        // Act
        var refusal = _factory.Create("awaiting_confirmation", "write_item", null, null, Guid.Empty, pendingActionId: actionId);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.ConfirmationRequired, refusal.Code),
            () => Assert.Equal(actionId, refusal.PendingActionId),
            () => Assert.Contains(actionId.ToString(), refusal.ConfirmationUrl, StringComparison.Ordinal));
    }

    [Fact]
    public void Create_WhenInternalReason_ShouldAnswerGenericCodeWithoutRawReason_AC4_3()
    {
        // Act
        var refusal = _factory.Create("some_internal_detail", "list_items", null, null, Guid.Empty);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.ToolUnavailable, refusal.Code),
            () => Assert.DoesNotContain("some_internal_detail", refusal.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Create_WhenRateLimited_ShouldDefaultRetryDelay_AC4_5()
    {
        // Act
        var refusal = _factory.Create("rate_limited", "list_items", null, null, Guid.Empty);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(McpRefusalCodes.RateLimited, refusal.Code),
            () => Assert.Equal(60, refusal.RetryAfterSeconds));
    }

    [Fact]
    public async Task CheckGrantAsync_WhenActiveMember_ShouldAllowAndRecordUse_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();
        scenario.Prepare();
        var guard = new AiMcpTokenGuard(scenario.Connections, scenario.Membership, scenario.Clock);

        // Act
        var allowed = await guard.CheckGrantAsync(scenario.ConnectionId, McpFixture.Subject, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(allowed),
            () => Assert.NotNull(scenario.Connection!.LastUsedAt));
    }

    [Fact]
    public async Task CheckGrantAsync_WhenMemberRemoved_ShouldRefuseAndRevokeWithMemberRemoval_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutMembership();
        scenario.Prepare();
        var guard = new AiMcpTokenGuard(scenario.Connections, scenario.Membership, scenario.Clock);

        // Act
        var allowed = await guard.CheckGrantAsync(scenario.ConnectionId, McpFixture.Subject, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.False(allowed),
            () => Assert.Equal(AiMcpRevocationReason.MemberRemoved, scenario.Connection!.RevokedReason));
    }

    [Fact]
    public async Task CheckGrantAsync_WhenConnectionRevoked_ShouldRefuse_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRevokedConnection();
        scenario.Prepare();
        var guard = new AiMcpTokenGuard(scenario.Connections, scenario.Membership, scenario.Clock);

        // Act
        var allowed = await guard.CheckGrantAsync(scenario.ConnectionId, McpFixture.Subject, CancellationToken.None);

        // Assert
        Assert.False(allowed);
    }

    [Fact]
    public async Task CheckGrantAsync_WhenConnectionUnknown_ShouldRefuse_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();
        scenario.Prepare();
        var guard = new AiMcpTokenGuard(scenario.Connections, scenario.Membership, scenario.Clock);

        // Act
        var allowed = await guard.CheckGrantAsync(Guid.NewGuid(), McpFixture.Subject, CancellationToken.None);

        // Assert
        Assert.False(allowed);
    }
}
