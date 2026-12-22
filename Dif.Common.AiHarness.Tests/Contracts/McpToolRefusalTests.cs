using Dif.Common.AiHarness.Contracts.Mcp;

namespace Dif.Common.AiHarness.Tests.Contracts;

public class McpToolRefusalTests
{
    private readonly McpToolRefusalFixture _fixture = new();

    [Theory]
    [InlineData(McpWhoCanGrant.TenantOwner, "CompanyOwner")]
    [InlineData(McpWhoCanGrant.TenantAdministrator, "RoleAdministrator")]
    [InlineData(McpWhoCanGrant.UserInClient, "UserInClient")]
    public void Serialize_WhenWhoCanGrant_ShouldKeepTheWireValue_AC5_1(
        McpWhoCanGrant whoCanGrant,
        string expectedWireValue)
    {
        // Arrange
        var refusal = _fixture.RefusalWhoCanGrant(whoCanGrant).Build();

        // Act
        var json = McpToolRefusalFixture.Serialize(refusal);

        // Assert
        Assert.Multiple(
            () => Assert.Contains($"\"whoCanGrant\":\"{expectedWireValue}\"", json),
            () => Assert.Contains("\"message\":\"Missing right.\"", json),
            () => Assert.DoesNotContain("messageFr", json));
    }

    [Fact]
    public void Deserialize_WhenWireValueIsRoleAdministrator_ShouldReadTenantAdministrator_AC5_1()
    {
        // Arrange
        var json = McpToolRefusalFixture.Serialize(
            _fixture.RefusalWhoCanGrant(McpWhoCanGrant.TenantAdministrator).Build());

        // Act
        var refusal = McpToolRefusalFixture.Deserialize(json);

        // Assert
        Assert.Equal(McpWhoCanGrant.TenantAdministrator, refusal.WhoCanGrant);
    }
}
