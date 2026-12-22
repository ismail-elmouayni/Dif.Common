using System.Net;
using Bunit;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;
using Dif.Common.AiHarness.Web.Components.Views;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiConnectionsViewTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiConnectionsView_WhenLoaded_ShouldRenderOneCardPerProviderAndTheMcpCard()
    {
        _fixture.Http.Answer("GET", "/ai/providers", HttpStatusCode.OK, new[] { AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo() });
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, Array.Empty<Dif.Common.AiHarness.Contracts.AiConnectionResponse>());
        _fixture.Http.Answer("GET", "/ai/mcp/info", HttpStatusCode.OK, new Dif.Common.AiHarness.Contracts.Mcp.McpServerInfoResponse("https://mcp.test/", true));
        _fixture.Http.Answer("GET", "/ai/mcp/connections", HttpStatusCode.OK, AiTestData.Paged<Dif.Common.AiHarness.Contracts.Mcp.McpConnectionResponse>(0));

        var view = _fixture.RenderComponent<AiConnectionsView>();

        view.WaitForAssertion(() => Assert.Equal(2, view.FindAll("section.aih-provider").Count));
        Assert.Multiple(
            () => Assert.NotEmpty(view.FindAll("[data-testid='aih-mcp-card']")),
            () => Assert.Equal("https://mcp.test/", view.Find("input.aih-address-field").GetAttribute("value")));
    }

    [Fact]
    public void AiConnectionsView_WhenNoAnswer_ShouldShowTheUnavailableAlert()
    {
        _fixture.Http.NoAnswer("GET", "/ai/providers");
        _fixture.Http.NoAnswer("GET", "/ai/connections");

        var view = _fixture.RenderComponent<AiConnectionsView>();

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[role='alert']")));
        Assert.Equal("common.unavailable", view.Find("[role='alert']").TextContent);
    }
}
