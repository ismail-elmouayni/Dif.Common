using System.Text.Json;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class ListAiConnectionsTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task ListAsync_WhenCallerHasConnection_ShouldReturnHintOnlyNeverTheKey_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithStoredConnection();

        // Act
        var result = await scenario.ListAsync();

        // Assert
        var json = JsonSerializer.Serialize(result.Value);
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Single(result.Value),
            () => Assert.Equal("1234", result.Value[0].KeyHint),
            () => Assert.DoesNotContain("sk-ant-stored", json, StringComparison.Ordinal),
            () => Assert.DoesNotContain("KeyCiphertext", json, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListAsync_WhenAnotherUserHasConnection_ShouldNotListIt_AC3_1()
    {
        // Arrange
        var scenario = _fixture.Connections().WithConnectionOfAnotherUser();

        // Act
        var result = await scenario.ListAsync();

        // Assert
        Assert.Empty(result.Value);
    }
}
