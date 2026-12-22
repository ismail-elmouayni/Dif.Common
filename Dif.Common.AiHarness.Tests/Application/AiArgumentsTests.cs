using Dif.Common.AiHarness.Application.Capabilities;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiArgumentsTests
{
    private readonly AiCapabilityFixture _fixture = new();

    [Fact]
    public void OptionalUuid_WhenTenantIdSuppliedByModel_ShouldIgnoreIt_AC2_4()
    {
        // Arrange
        var arguments = _fixture.Arguments("{\"itemId\":\"5b0c8c4e-2f1a-4d7e-9a6b-1c2d3e4f5a6b\",\"tenantId\":\"00000000-0000-0000-0000-000000000001\"}").Build();

        // Act
        var itemId = arguments.Uuid("itemId");

        // Assert
        Assert.Equal(Guid.Parse("5b0c8c4e-2f1a-4d7e-9a6b-1c2d3e4f5a6b"), itemId);
    }

    [Fact]
    public void Text_WhenMissing_ShouldThrowArgumentExceptionNamingTheField()
    {
        // Arrange
        var arguments = _fixture.Arguments("{}").Build();

        // Act
        var exception = Assert.Throws<AiArgumentException>(() => arguments.Text("label"));

        // Assert
        Assert.Equal("label", exception.ArgumentName);
    }

    [Fact]
    public void OptionalInt_WhenAboveMaximum_ShouldClampToMaximum()
    {
        // Arrange
        var arguments = _fixture.Arguments("{\"pageSize\":500}").Build();

        // Act
        var size = arguments.OptionalInt("pageSize", 10, 1, 25);

        // Assert
        Assert.Equal(25, size);
    }

    [Fact]
    public void OptionalDate_WhenInvalidFormat_ShouldThrow()
    {
        // Arrange
        var arguments = _fixture.Arguments("{\"day\":\"22/12/2026\"}").Build();

        // Act & Assert
        Assert.Throws<AiArgumentException>(() => arguments.OptionalDate("day"));
    }
}
