using Dif.Common.AiHarness.Application.Ports;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

/// <summary>
/// One measurement per MCP call through the observer port (the host records its own metrics): the kind of the tool and the closed outcome. The tool
/// name and the arguments are never part of a measurement.
/// </summary>
public class McpCallObserverTests
{
    private readonly McpFixture _fixture = new();

    [Fact]
    public async Task CallAsync_WhenReadToolCompleted_ShouldMeasureReadSuccess_AC4_4()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        await scenario.CallAsync("list_items", """{"label":"a"}""");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Read, AiMcpCallOutcome.Success)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenWriteToolAwaitsConfirmation_ShouldMeasureWriteSuccess_AC5_5()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        await scenario.CallAsync("write_item", """{"label":"a"}""");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Write, AiMcpCallOutcome.Success)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenArgumentsInvalid_ShouldMeasureValidation_AC5_1()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        await scenario.CallAsync("list_items", """{"label":42}""");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Read, AiMcpCallOutcome.Validation)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenRateLimited_ShouldMeasureForbidden_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRateLimit(TimeSpan.FromSeconds(12));

        // Act
        await scenario.CallAsync("list_items");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Read, AiMcpCallOutcome.Forbidden)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenConnectionRevoked_ShouldMeasureForbidden_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithRevokedConnection();

        // Act
        await scenario.CallAsync("list_items");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Read, AiMcpCallOutcome.Forbidden)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenMemberLost_ShouldMeasureForbiddenExactlyOnce_AC4_5()
    {
        // Arrange
        var scenario = _fixture.Mcp().WithoutMembership();

        // Act
        await scenario.CallAsync("list_items");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Read, AiMcpCallOutcome.Forbidden)], scenario.Observer.Measurements);
    }

    [Fact]
    public async Task CallAsync_WhenToolUnknown_ShouldMeasureNotFoundWithOtherKind_AC4_3()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        await scenario.CallAsync("drop_all_tables");

        // Assert
        Assert.Equal([new AiMcpCallMeasurement(AiMcpCallKind.Other, AiMcpCallOutcome.NotFound)], scenario.Observer.Measurements);
    }
}
