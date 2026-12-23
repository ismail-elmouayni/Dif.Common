using Bunit;
using Dif.Common.AiHarness.Contracts.Mcp;
using Dif.Common.AiHarness.Web.Components.Shared.Connections;

namespace Dif.Common.AiHarness.Front.Tests.Components;

/// <summary>The connection of an external client: the client choice, the address and its copy.</summary>
public sealed class McpConnectCardTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IRenderedComponent<McpConnectCard> Render(bool enabled = true) =>
        _fixture.RenderComponent<McpConnectCard>(parameters => parameters.Add(p => p.Info, new McpServerInfoResponse("https://mcp.test/", enabled)));

    [Fact]
    public void McpConnectCard_WhenAddressIsCopied_ShouldSayItNextToTheTransferSentence_AC8_2_AC8_3()
    {
        var card = Render();

        card.Find("[data-testid='aih-mcp-copy']").Click();

        Assert.Multiple(
            () => Assert.Equal("writeText https://mcp.test/", Assert.Single(_fixture.ClipboardCalls)),
            () => Assert.Equal("mcp.copied", card.Find("[data-testid='aih-mcp-copy']").TextContent),
            () => Assert.Equal("mcp.copied", card.Find("[role='status']").TextContent),
            () => Assert.Equal("mcp.transfer.short", card.Find("[data-testid='aih-mcp-transfer']").TextContent),
            () => Assert.Equal(3, card.FindAll("input[type='radio']").Count));
    }

    [Fact]
    public void McpConnectCard_WhenCopyIsRefused_ShouldSelectTheAddressAndExplain_AC8_2()
    {
        _fixture.WithClipboardRefused();
        var card = Render();

        card.Find("[data-testid='aih-mcp-copy']").Click();

        var status = card.Find("[data-testid='aih-mcp-copy-status']");
        Assert.Multiple(
            () => Assert.Equal("mcp.copyError", status.TextContent),
            () => Assert.Equal("aih-error", status.ClassName),
            () => Assert.Equal($"selectField {card.Find("input.aih-address-field").Id}", _fixture.ClipboardCalls[^1]));
    }

    [Fact]
    public void McpConnectCard_WhenNotEnabled_ShouldHideTheAddressAndExplainWhy_AC11_4()
    {
        var card = Render(enabled: false);

        Assert.Multiple(
            () => Assert.Equal("mcp.unavailable", card.Find("[data-testid='aih-mcp-unavailable']").TextContent),
            () => Assert.Empty(card.FindAll("input")));
    }

    [Fact]
    public void McpConnectCard_WhenAddressCouldNotBeRead_ShouldShowAnAlertAndRetry_AC11_4()
    {
        var retries = 0;
        var card = _fixture.RenderComponent<McpConnectCard>(parameters => parameters.Add(p => p.OnRetry, () => retries++));

        card.Find("[data-testid='aih-mcp-info-retry']").Click();

        Assert.Multiple(
            () => Assert.Equal("mcp.address.error", card.Find("[role='alert'] .aih-error").TextContent),
            () => Assert.Equal(1, retries));
    }

    [Fact]
    public void McpConnectCard_WhenTheClipboardModuleIsMissing_ShouldExplainInsteadOfFailing_AC8_2()
    {
        _fixture.WithClipboardModuleMissing();
        var card = Render();

        card.Find("[data-testid='aih-mcp-copy']").Click();

        Assert.Multiple(
            () => Assert.Equal("mcp.copyError", card.Find("[data-testid='aih-mcp-copy-status']").TextContent),
            () => Assert.Equal("mcp.copy", card.Find("[data-testid='aih-mcp-copy']").TextContent));
    }
}
