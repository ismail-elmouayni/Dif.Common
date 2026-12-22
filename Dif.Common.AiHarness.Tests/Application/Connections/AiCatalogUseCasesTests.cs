using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application.Connections;

public class AiCatalogUseCasesTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task ListCatalogAsync_WhenProviderNotDeclared_ShouldNotOfferItsModels_AC3_3()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.ListCatalogAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.DoesNotContain(result.Value, model => model.Provider == AiProviderId.Gemini.Value),
            () => Assert.All(result.Value, model => Assert.Equal("UserApiKey", model.AuthMode)));
    }

    [Fact]
    public async Task OnboardingAsync_WhenNoOverride_ShouldOfferBuiltInProvidersWithKeyPages_AC3_3()
    {
        // Arrange
        var scenario = _fixture.Connections();

        // Act
        var result = await scenario.OnboardingAsync();

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal(3, result.Value.Count),
            () => Assert.All(result.Value, item => Assert.StartsWith("https://", item.KeyPageUrl, StringComparison.Ordinal)));
    }
}
