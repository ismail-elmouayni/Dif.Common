using Dif.Common.AiHarness.Application.Mcp;
using Dif.Common.ResultExtensions.Errors;

namespace Dif.Common.AiHarness.Tests.Application.Mcp;

public class McpServerInfoAndRegistrationTests
{
    private readonly McpFixture _fixture = new();

    [Fact]
    public async Task ServerInfoAsync_ShouldReturnPublicMcpAddressAndEnabledFlag_AC4_1()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.ServerInfoAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal("https://mcp.example.test/mcp", result.Value.ServerUrl),
            () => Assert.True(result.Value.Enabled));
    }

    [Fact]
    public async Task RegisterAsync_WhenHttpsRedirectAndCleanName_ShouldRegisterClient_AC4_3()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.RegisterAsync("  Client\u0007 One  ", "https://client.example.test/callback");
        var client = await scenario.Server.FindClientAsync(result.Value.ClientId, CancellationToken.None);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsSuccess),
            () => Assert.Equal("Client One", result.Value.DisplayName),
            () => Assert.Single(result.Value.RedirectUris),
            () => Assert.NotNull(client));
    }

    [Theory]
    [InlineData("http://client.example.test/callback")]
    [InlineData("https://client.example.test/callback#fragment")]
    [InlineData("https://client.example.test/*")]
    [InlineData("myapp://callback")]
    public async Task RegisterAsync_WhenRedirectUriNotAccepted_ShouldRefuseAsValidation_AC4_3(string redirectUri)
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.RegisterAsync("Client", redirectUri);

        // Assert
        Assert.Multiple(
            () => Assert.True(result.IsFailed),
            () => Assert.IsType<ValidationError>(result.Errors[0]));
    }

    [Fact]
    public async Task RegisterAsync_WhenLoopbackHttp_ShouldAccept_AC4_3()
    {
        // Arrange
        var scenario = _fixture.Mcp();

        // Act
        var result = await scenario.RegisterAsync("Desktop", "http://127.0.0.1:5005/callback");

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void CleanName_WhenBlankOrTooLong_ShouldUseDefaultOrBoundLength_AC4_3()
    {
        // Act & Assert
        Assert.Multiple(
            () => Assert.Equal(McpRedirectUriRules.DefaultName, McpRedirectUriRules.CleanName("   ")),
            () => Assert.Equal(McpRedirectUriRules.MaxNameLength, McpRedirectUriRules.CleanName(new string('a', 500)).Length));
    }
}
