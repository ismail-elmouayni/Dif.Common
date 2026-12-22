using Dif.Common.AiHarness.Application.Policy.UpdateAiPolicy;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Policy;

public class AiPolicyAdministrationTests
{
    private readonly AiPolicyFixture _fixture = new();

    [Fact]
    public async Task GetAsync_WhenAdministrator_ShouldListEveryRegisteredFamilyAndLevel_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();

        // Act
        var result = await scenario.GetAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Rules.Count),
            () => Assert.All(result.Value.Rules, rule => Assert.Equal(AiPolicyDecision.Forbidden.ToString(), rule.Decision)));
    }

    [Fact]
    public async Task GetAsync_WhenMember_ShouldRefuseAsForbidden_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy();

        // Act
        var result = await scenario.GetAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal("Forbidden", result.Errors[0].Metadata["ErrorType"]));
    }

    [Fact]
    public async Task GetAsync_WhenAnotherTenant_ShouldReportNotFound_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();

        // Act
        var result = await scenario.GetAsync(Guid.NewGuid());

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]));
    }

    [Fact]
    public async Task UpdateAsync_WhenAdministrator_ShouldStoreRulesProvidersAndAudit_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(
            scenario.TenantId,
            Enabled: true,
            AllowedProviders: ["Anthropic"],
            Rules: [new AiPolicyRuleDto("Reading", "Read", "Allowed")]);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        var stored = await scenario.StoredAsync();
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.NotNull(stored),
            () => Assert.True(stored!.Enabled),
            () => Assert.Equal([AiProviderId.Anthropic], stored!.AllowedProviders),
            () => Assert.Equal(AiPolicyDecision.Allowed, stored!.RuleFor(_aiChatFixtureReading, AiEffectLevel.Read)),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.policy.updated"),
            () => Assert.Equal(1, scenario.UnitOfWorkSaves));
    }

    [Fact]
    public async Task UpdateAsync_WhenRuleNamesUnregisteredCombination_ShouldLeavePolicyUnchanged_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["Anthropic"], [new AiPolicyRuleDto("Writing", "Read", "Allowed")]);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]),
            () => Assert.Null(scenario.StoredAsync().GetAwaiter().GetResult()));
    }

    [Fact]
    public async Task UpdateAsync_WhenRuleAllowsConfirmationLevel_ShouldRefuseAndKeepPolicy_AC5_2()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator().WithPolicy();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["Anthropic"], [new AiPolicyRuleDto("Writing", "Validate", "Allowed")]);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        var stored = await scenario.StoredAsync();
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(AiPolicyDecision.RequireConfirmation, stored!.RuleFor(_aiChatFixtureWriting, AiEffectLevel.Validate)));
    }

    [Fact]
    public async Task UpdateAsync_WhenExternalClientNamedAsProvider_ShouldRefuse_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["ExternalMcp"], []);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Equal(nameof(UpdateAiPolicyCommand.AllowedProviders), ((ValidationError)result.Errors[0]).PropertyName));
    }

    [Fact]
    public async Task UpdateAsync_WhenUndeclaredProvider_ShouldRefuse_AC3_3()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["OpenAI"], []);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public async Task UpdateAsync_WhenPlatformProviderNotOffered_ShouldRefuse_AC3_5()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["LocalCompta"], []);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.True(result.IsFailed);
    }

    [Fact]
    public async Task UpdateAsync_WhenPlatformProviderOffered_ShouldAllowIt_AC3_5()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator().WithLocalOffered();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, ["LocalCompta"], []);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(["LocalCompta"], result.Value.AllowedProviders));
    }

    [Fact]
    public async Task UpdateAsync_WhenExternalMcpSwitchTouched_ShouldAuditItSeparately_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, [], [], AllowExternalMcpClients: true);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Value.AllowExternalMcpClients),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.policy_mcp"));
    }

    [Fact]
    public async Task UpdateAsync_WhenMember_ShouldRefuse_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy();
        var command = new UpdateAiPolicyCommand(scenario.TenantId, true, [], []);

        // Act
        var result = await scenario.UpdateAsync(command);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Null(scenario.StoredAsync().GetAwaiter().GetResult()));
    }

    [Fact]
    public async Task SuspendAsync_WhenAdministrator_ShouldSuspendAndAudit_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator().WithPolicy();

        // Act
        var result = await scenario.SuspendAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.NotNull(result.Value.SuspendedAt),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.policy.suspended"));
    }

    [Fact]
    public async Task ResumeAsync_WhenSuspended_ShouldResumeAndAudit_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().AsAdministrator().WithSuspendedPolicy();

        // Act
        var result = await scenario.ResumeAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Null(result.Value.SuspendedAt),
            () => Assert.Contains(scenario.Audit.Records, record => record.Action == "ai.policy.resumed"));
    }

    [Fact]
    public async Task SuspendAsync_WhenMember_ShouldRefuse_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().WithPolicy();

        // Act
        var result = await scenario.SuspendAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Null(scenario.StoredAsync().GetAwaiter().GetResult()!.SuspendedAt));
    }

    [Fact]
    public async Task StatusAsync_WhenSuspended_ShouldGrantNothing_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().WithSuspendedPolicy();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.Value.Suspended),
            () => Assert.All(result.Value.Delegation, item => Assert.Equal(AiPolicyDecision.Forbidden.ToString(), item.Decision)));
    }

    [Fact]
    public async Task StatusAsync_WhenActiveMemberCanWrite_ShouldShowMinimumOfPolicyAndRight_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Policy().WithPolicy();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.False(result.Value.Suspended),
            () => Assert.Equal(["Anthropic"], result.Value.AllowedProviders),
            () => Assert.Equal(AiPolicyDecision.Allowed.ToString(), result.Value.Delegation.Single(item => item.Family == "Reading").Decision),
            () => Assert.Equal(AiPolicyDecision.RequireConfirmation.ToString(), result.Value.Delegation.Single(item => item.Family == "Writing").Decision));
    }

    [Fact]
    public async Task StatusAsync_WhenReadOnlyMember_ShouldForbidWriteLevels_AC4_6()
    {
        // Arrange
        var scenario = _fixture.Policy().WithPolicy().WithReadOnlyMember();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiPolicyDecision.Allowed.ToString(), result.Value.Delegation.Single(item => item.Family == "Reading").Decision),
            () => Assert.Equal(AiPolicyDecision.Forbidden.ToString(), result.Value.Delegation.Single(item => item.Family == "Writing").Decision));
    }

    private static readonly AiCapabilityFamily _aiChatFixtureReading = new("Reading");
    private static readonly AiCapabilityFamily _aiChatFixtureWriting = new("Writing");
}
