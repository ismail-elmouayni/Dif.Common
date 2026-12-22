using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Domain;

public class AiCapabilityFamilyTests
{
    [Fact]
    public void TryParse_WhenNameIsGiven_ShouldKeepTheName_AC5_2()
    {
        var parsed = AiCapabilityFamily.TryParse("Catalog", out var family);

        Assert.Multiple(
            () => Assert.True(parsed),
            () => Assert.Equal("Catalog", family.Name));
    }

    [Fact]
    public void TryParse_WhenNameIsBlank_ShouldFail_AC5_2()
    {
        var parsed = AiCapabilityFamily.TryParse("   ", out _);

        Assert.False(parsed);
    }

    [Fact]
    public void Equals_WhenSameName_ShouldBeEqual_AC5_2()
    {
        var first = new AiCapabilityFamily("Catalog");
        var second = new AiCapabilityFamily("Catalog");

        Assert.Equal(first, second);
    }
}
