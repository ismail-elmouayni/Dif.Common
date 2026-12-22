using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.ValueObjects;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiCapabilityRegistryTests
{
    private readonly AiCapabilityFixture _fixture = new();

    [Fact]
    public void Constructor_WhenNamesUnique_ShouldRegisterEveryCapability()
    {
        // Arrange
        var registry = _fixture.Capability("list_items").BuildRegistry(_fixture.Capability("get_item").Build());

        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(2, registry.All.Count),
            () => Assert.True(registry.TryGet("get_item", out _)));
    }

    [Fact]
    public void Constructor_WhenDuplicateName_ShouldThrow_AC2_1()
    {
        // Arrange
        var duplicate = _fixture.Capability("list_items").Build();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => _fixture.Capability("list_items").BuildRegistry(duplicate));
    }

    [Fact]
    public void Constructor_WhenValidateCapabilityWithoutSnapshot_ShouldThrow_AC5_3()
    {
        // Arrange
        var capability = _fixture.Capability("write_item").AtLevel(AiEffectLevel.Validate).Build();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => new AiCapabilityRegistry([capability]));
    }

    [Fact]
    public void Constructor_WhenValidateCapabilityWithSnapshotAndVerification_ShouldSupportFamilyAndLevel_AC5_3()
    {
        // Arrange
        var capability = _fixture.Capability("write_item").AtLevel(AiEffectLevel.Validate).WithSnapshotAndVerification().Build();

        // Act
        var registry = new AiCapabilityRegistry([capability]);

        // Assert
        Assert.Multiple(
            () => Assert.True(registry.Supports(new AiCapabilityFamily("Reading"), AiEffectLevel.Validate)),
            () => Assert.False(registry.Supports(new AiCapabilityFamily("Writing"), AiEffectLevel.Validate)));
    }

    [Fact]
    public void Constructor_WhenSchemaMissing_ShouldThrow_AC2_1()
    {
        // Arrange
        var capability = _fixture.Capability("no_schema").WithEmptySchema().Build();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => new AiCapabilityRegistry([capability]));
    }
}
