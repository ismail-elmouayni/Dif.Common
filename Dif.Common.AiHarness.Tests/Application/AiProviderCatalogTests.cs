using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiProviderCatalogTests
{
    private readonly AiOptionsFixture _fixture = new();

    [Fact]
    public void Onboarding_WhenNoOverride_ShouldOfferBuiltInProvidersWithKeyPages_AC3_3()
    {
        // Act
        var list = _fixture.Onboarding().Build().List();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(3, list.Count),
            () => Assert.Contains(list, item => item.Provider.Equals(AiProviderId.Anthropic) && item.KeyPrefixHint == "sk-ant-"),
            () => Assert.All(list, item => Assert.Contains("billed separately", item.BillingNotice, StringComparison.Ordinal)));
    }

    [Fact]
    public void Onboarding_WhenOverrideGiven_ShouldReplaceOnlyThatField_AC3_3()
    {
        // Act
        var list = _fixture.Onboarding().WithOverride("OpenAI", "My OpenAI").WithOverride("Unknown!!", "ignored").Build().List();

        // Assert
        Assert.Multiple(
            () => Assert.Equal("My OpenAI", list.Single(item => item.Provider.Equals(AiProviderId.OpenAI)).DisplayName),
            () => Assert.Equal("https://platform.openai.com/api-keys", list.Single(item => item.Provider.Equals(AiProviderId.OpenAI)).KeyPageUrl),
            () => Assert.Equal(3, list.Count));
    }

    [Fact]
    public void ModelCatalog_WhenModelDenied_ShouldNotBeAllowed_AC3_3()
    {
        // Arrange
        var catalog = _fixture.ModelCatalog()
            .WithEntry("Anthropic", "old-model", supportsToolCalling: false)
            .WithEntry("Anthropic", "new-model", supportsToolCalling: null)
            .Build();

        // Act & Assert
        Assert.Multiple(
            () => Assert.False(catalog.IsAllowed(AiProviderId.Anthropic, "old-model")),
            () => Assert.True(catalog.IsAllowed(AiProviderId.Anthropic, "new-model")),
            () => Assert.True(catalog.IsAllowed(AiProviderId.OpenAI, "old-model")));
    }

    [Fact]
    public void ModelCatalog_WhenLabelMissing_ShouldUseModelId_AC3_3()
    {
        // Arrange
        var catalog = _fixture.ModelCatalog().WithEntry("Gemini", "gemini-x", supportsToolCalling: true).Build();

        // Act & Assert
        Assert.Equal("gemini-x", catalog.DisplayNameOf(AiProviderId.Gemini, "gemini-x"));
    }
}
