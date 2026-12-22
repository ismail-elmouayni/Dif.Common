using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiProviderIdTests
{
    private readonly AiDomainFixture _fixture = new();

    [Theory]
    [InlineData("Anthropic")]
    [InlineData("anthropic")]
    [InlineData("LocalEngine")]
    [InlineData("my-provider_2")]
    public void TryParse_WhenValidIdentifier_ShouldSucceed(string value)
    {
        // Act
        var (success, id) = _fixture.ProviderId(value).TryParse();

        // Assert
        Assert.Multiple(
            () => Assert.True(success),
            () => Assert.Equal(value, id.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1provider")]
    [InlineData("a")]
    [InlineData("has space")]
    [InlineData("drop;table")]
    public void TryParse_WhenInvalidIdentifier_ShouldFail(string value)
    {
        // Act
        var (success, _) = _fixture.ProviderId(value).TryParse();

        // Assert
        Assert.False(success);
    }

    [Fact]
    public void Equals_WhenSameIdentifierWithDifferentCase_ShouldBeEqual()
    {
        // Arrange
        var lower = _fixture.ProviderId("openai").Create();
        var canonical = AiProviderId.OpenAI;

        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(canonical, lower),
            () => Assert.Equal(canonical.GetHashCode(), lower.GetHashCode()));
    }

    [Fact]
    public void Create_WhenInvalidIdentifier_ShouldThrow()
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => _fixture.ProviderId("not valid!").Create());

        // Assert
        Assert.Equal("value", exception.ParamName);
    }
}
