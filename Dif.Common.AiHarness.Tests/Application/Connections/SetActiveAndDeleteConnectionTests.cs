using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class SetActiveAndDeleteConnectionTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task ActivateAsync_WhenNotVerified_ShouldRefuse_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithStoredConnection();

        // Act
        var result = await scenario.ActivateAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.False(Assert.Single(scenario.Store.Connections).IsActive));
    }

    [Fact]
    public async Task ActivateAsync_WhenVerifiedAndConsented_ShouldActivate_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithStoredConnection(verified: true);

        // Act
        var result = await scenario.ActivateAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(result.Value.IsActive),
            () => Assert.True(Assert.Single(scenario.Store.Connections).IsActive));
    }

    [Fact]
    public async Task DeleteAsync_WhenConnectionExists_ShouldRemoveIt_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithStoredConnection();

        // Act
        var result = await scenario.DeleteAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Empty(scenario.Store.Connections));
    }

    [Fact]
    public async Task DeleteAsync_WhenAnotherUserOwnsConnection_ShouldFailAndKeepIt_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithConnectionOfAnotherUser();

        // Act
        var result = await scenario.DeleteAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.Single(scenario.Store.Connections));
    }
}
