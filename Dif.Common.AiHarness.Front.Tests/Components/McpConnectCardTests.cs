using Bunit;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class McpConnectCardTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void McpConnectCard_WhenEnabled_ShouldShowTheStepsTheChecksAndThreeGuides()
    {
        var card = _fixture.WithProductName("Produit test").RenderComponent<McpConnectCard>(parameters => parameters
            .Add(p => p.Info, new McpServerInfoResponse("https://mcp.test/", true)));

        Assert.Multiple(
            () => Assert.Equal(4, card.FindAll("[aria-label='mcp.steps.title'] li").Count),
            () => Assert.Contains("mcp.steps.3", card.Find("[aria-label='mcp.steps.title'] li:nth-child(3)").TextContent),
            () => Assert.Contains("Produit test", card.Find("[aria-label='mcp.steps.title'] li:nth-child(3)").TextContent),
            () => Assert.Equal("mcp.checks.title", card.Find(".aih-mcp-checks strong").TextContent),
            () => Assert.Equal(3, card.FindAll("[data-testid='aih-mcp-guide']").Count));
    }

    [Fact]
    public void McpConnectCard_WhenNotEnabled_ShouldHideTheAddressAndExplainWhy()
    {
        var card = _fixture.RenderComponent<McpConnectCard>(parameters => parameters
            .Add(p => p.Info, new McpServerInfoResponse("https://mcp.test/", false)));

        Assert.Multiple(
            () => Assert.Equal("mcp.unavailable", card.Find("[data-testid='aih-mcp-unavailable']").TextContent),
            () => Assert.Empty(card.FindAll("input.aih-address-field")));
    }
}
