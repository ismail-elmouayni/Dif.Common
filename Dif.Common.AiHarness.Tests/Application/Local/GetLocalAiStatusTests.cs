using Dif.Common.AiHarness.Application.Local;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.ResultExtensions.Errors;
using Dif.Common.UseCaseHandling.Handlers;

namespace Dif.Common.AiHarness.Tests.Application.Local;

public class GetLocalAiStatusTests
{
    private readonly LocalAiStatusFixture _fixture = new();

    [Fact]
    public async Task StatusAsync_WhenNotOffered_ShouldNotProbeTheService_AC3_5()
    {
        // Arrange
        var scenario = _fixture.Local();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.False(result.Value.Offered),
            () => Assert.Equal(0, scenario.ProbeCalls));
    }

    [Fact]
    public async Task StatusAsync_WhenOffered_ShouldMapObservationAndConfiguration_AC3_5()
    {
        // Arrange
        var scenario = _fixture.Local().Offered();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.True(result.Value.Offered),
            () => Assert.Equal(AiNames.LocalStates.Ready, result.Value.State),
            () => Assert.True(result.Value.ServiceReachable),
            () => Assert.True(result.Value.ModelReady),
            () => Assert.Equal("local-model", result.Value.ModelId),
            () => Assert.Equal(1, scenario.ProbeCalls));
    }

    [Fact]
    public async Task StatusAsync_WhenModelNotReady_ShouldNotReportItReady_AC3_5()
    {
        // Arrange
        var observation = new LocalAiObservation(
            AiNames.LocalStates.ModelMissing,
            ServiceReachable: true,
            ModelReady: false,
            ModelId: null,
            ModelVersion: null,
            Quantization: null,
            Engine: null,
            Provisional: false,
            CheckedAt: LocalAiStatusFixture.Now,
            Message: "The model is missing.");
        var scenario = _fixture.Local().Offered().WithObservation(observation);

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(AiNames.LocalStates.ModelMissing, result.Value.State),
            () => Assert.False(result.Value.ModelReady));
    }

    [Fact]
    public async Task StatusAsync_WhenNoProbeRegistered_ShouldReportUnreachableNeverReady_AC3_5()
    {
        // Arrange
        var scenario = _fixture.Local().Offered().WithUnavailableDefault();

        // Act
        var result = await scenario.StatusAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.False(result.Value.ServiceReachable),
            () => Assert.False(result.Value.ModelReady),
            () => Assert.NotEqual(AiNames.LocalStates.Ready, result.Value.State));
    }

    [Fact]
    public async Task StatusAsync_WhenAnotherTenant_ShouldReportNotFound_AC5_4()
    {
        // Arrange
        var scenario = _fixture.Local().Offered();

        // Act
        var result = await scenario.StatusAsync(Guid.NewGuid());

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<NotFoundError>(result.Errors[0]),
            () => Assert.Equal(0, scenario.ProbeCalls));
    }
}
