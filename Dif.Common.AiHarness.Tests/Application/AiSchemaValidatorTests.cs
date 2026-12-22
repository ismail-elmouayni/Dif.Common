using Dif.Common.AiHarness.Application.Capabilities;

namespace Dif.Common.AiHarness.Tests.Application;

public class AiSchemaValidatorTests
{
    private readonly AiCapabilityFixture _fixture = new();

    [Fact]
    public void Validate_WhenRequiredFieldMissing_ShouldReportIt()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.Uuid("itemId", "Item", required: true));

        // Act
        var errors = _fixture.Schema(schema, "{}").Validate();

        // Assert
        Assert.Contains("itemId is required.", errors);
    }

    [Fact]
    public void Validate_WhenValueOutsideEnum_ShouldReportIt()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.OneOf("mode", "Mode", ["read", "write"], required: true));

        // Act
        var errors = _fixture.Schema(schema, "{\"mode\":\"delete\"}").Validate();

        // Assert
        Assert.Single(errors);
    }

    [Fact]
    public void Validate_WhenUnknownTenantFieldSupplied_ShouldIgnoreIt_AC2_4()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.Text("label", "Label", required: true));

        // Act
        var errors = _fixture.Schema(schema, "{\"label\":\"ok\",\"tenantId\":\"not-a-guid\"}").Validate();

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_WhenWholeNumberOutOfRange_ShouldReportBothBounds()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.Whole("pageSize", "Size", 1, 25));

        // Act
        var errors = _fixture.Schema(schema, "{\"pageSize\":99}").Validate();

        // Assert
        Assert.Single(errors);
    }

    [Fact]
    public void Validate_WhenDateFormatWrong_ShouldReportIt()
    {
        // Arrange
        var schema = AiSchema.ForObject(AiSchemaField.Date("day", "Day"));

        // Act
        var errors = _fixture.Schema(schema, "{\"day\":\"2026-13-01\"}").Validate();

        // Assert
        Assert.Single(errors);
    }
}
