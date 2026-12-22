using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class AiConnectionModelsTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task ListModelsAsync_WhenListAlreadyCached_ShouldNotAskProvider_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a", "model-b").WithStoredConnection();

        // Act
        var result = await scenario.ListModelsAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Models.Count),
            () => Assert.Equal(0, scenario.Adapter.ListCalls),
            () => Assert.Equal(0, scenario.UnitOfWorkSaves));
    }

    [Fact]
    public async Task ListModelsAsync_WhenNeverListed_ShouldAskProviderOnceAndSave_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-a", "model-b").WithStoredConnection(listed: false);

        // Act
        var result = await scenario.ListModelsAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(2, result.Value.Models.Count),
            () => Assert.Equal(1, scenario.Adapter.ListCalls),
            () => Assert.Equal("sk-ant-stored-1234", scenario.Adapter.LastApiKey),
            () => Assert.Equal(1, scenario.UnitOfWorkSaves));
    }

    [Fact]
    public async Task RefreshModelsAsync_WhenProviderLists_ShouldReplaceCachedList_AC3_4()
    {
        // Arrange
        var scenario = _fixture.Connections().WithModels("model-c").WithStoredConnection();

        // Act
        var result = await scenario.RefreshModelsAsync(AiProviderId.Anthropic);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(["model-c"], result.Value.Models.Select(model => model.Id).ToArray()),
            () => Assert.Equal(1, scenario.Adapter.ListCalls));
    }

    [Fact]
    public async Task RefreshModelsAsync_WhenNoConnection_ShouldFail_AC3()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.RefreshModelsAsync(AiProviderId.Anthropic);

        // Assert
        Assert.True(result.IsFailed);
    }
}
