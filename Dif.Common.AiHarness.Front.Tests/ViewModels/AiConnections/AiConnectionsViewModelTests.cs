using System.Net;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiConnections;

/// <summary>The account page: one card per provider without the local assistant, the active connection, the local state and the reload after a change.</summary>
public sealed class AiConnectionsViewModelTests
{
    private readonly AiConnectionsFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenProvidersAndConnectionsLoad_ShouldBuildOneCardPerRemoteProvider()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo(), AiTestData.OpenAiInfo(), new("LocalCompta", "Local", "", "", ""))
            .WithConnections(AiTestData.Connection("Anthropic", active: true), AiTestData.Connection("OpenAI"));

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal(new[] { "Anthropic", "OpenAI" }, scenario.Page.Cards.Select(card => card.Provider).ToArray()),
            () => Assert.Equal("Anthropic", scenario.Page.ActiveProvider),
            () => Assert.Null(scenario.Page.LoadError),
            () => Assert.False(scenario.Page.Loading));
    }

    [Fact]
    public async Task LoadAsync_WhenProvidersUnreachable_ShouldReportUnavailable()
    {
        var scenario = _fixture.CreatePage()
            .WithProvidersNoAnswer()
            .WithConnections();

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.Page.LoadError),
            () => Assert.Empty(scenario.Page.Cards));
    }

    [Fact]
    public async Task LoadAsync_WhenConnectionsRejected_ShouldReportLoadError()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnectionsRejected();

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Equal("connections.loadError", scenario.Page.LoadError);
    }

    [Fact]
    public async Task LoadAsync_WhenTenantGiven_ShouldReadTheLocalStateOfTheTenant()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections()
            .WithLocalStatus(AiTestData.LocalStatus("Loading"));

        await scenario.ActAsync(page => page.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal(AiTestData.Tenant, scenario.Page.TenantId),
            () => Assert.Equal("Loading", scenario.Page.LocalStatus?.State));
    }

    [Fact]
    public async Task LoadAsync_WhenNoTenantGiven_ShouldNotReadTheLocalState()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections();

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Multiple(
            () => Assert.Null(scenario.Page.LocalStatus),
            () => Assert.DoesNotContain(scenario.Requests, request => request.Path.EndsWith("/local/status", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task LoadAsync_WhenMcpInfoAvailable_ShouldExposeTheServerAddress()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders()
            .WithConnections()
            .WithMcpInfo("https://mcp.test/mcp");

        await scenario.ActAsync(page => page.LoadAsync());

        Assert.Equal("https://mcp.test/mcp", scenario.Page.McpServer?.ServerUrl);
    }

    [Fact]
    public async Task ActAsync_WhenACardActivatesAConnection_ShouldReloadTheConnectionsAndShowTheActiveOne()
    {
        var scenario = _fixture.CreatePage()
            .WithProviders(AiTestData.AnthropicInfo())
            .WithConnections(AiTestData.Connection("Anthropic"))
            .WithConnections(AiTestData.Connection("Anthropic", active: true))
            .WithActivateAnswer("Anthropic", AiTestData.Connection("Anthropic", active: true))
            .WithModels("Anthropic", AiTestData.Models("Anthropic", "claude-small", AiTestData.Model("claude-small", "Compatible")));
        await scenario.ActAsync(page => page.LoadAsync());
        Assert.Null(scenario.Page.ActiveProvider);

        await scenario.ActAsync(page => page.CardFor("Anthropic")!.ActivateAsync());

        Assert.Multiple(
            () => Assert.Equal("Anthropic", scenario.Page.ActiveProvider),
            () => Assert.Equal(2, scenario.Requests.Count(request => request.Path == "/ai/connections")));
    }
}
