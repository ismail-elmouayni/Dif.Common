using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Web.Components.Shared.Chat;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiMessageViewTests : IDisposable
{
    private static readonly Guid _tenant = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f40");
    private static readonly Guid _conversation = new("0b1f7c2e-3d4a-4e5f-8a9b-1c2d3e4f5a6b");

    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IRenderedComponent<AiMessageView> Render(string kind, string content, Guid? action = null) =>
        _fixture.RenderComponent<AiMessageView>(parameters => parameters
            .Add(p => p.Message, new AiMessageResponse(Guid.NewGuid(), _conversation, kind, content, null, action, DateTimeOffset.UtcNow))
            .Add(p => p.TenantId, _tenant));

    [Fact]
    public void AiMessageView_WhenUserMessage_ShouldKeepTheTextAsPlainText()
    {
        var view = Render(AiNames.MessageKinds.User, "**pas gras**");

        Assert.Multiple(
            () => Assert.Contains("**pas gras**", view.Find(".aih-message-text").TextContent),
            () => Assert.Empty(view.FindAll("strong")),
            () => Assert.Equal("user", view.Find("[data-kind]").GetAttribute("data-kind")));
    }

    [Fact]
    public void AiMessageView_WhenAssistantMarkdown_ShouldRenderEmphasisAndInertLinks()
    {
        var view = Render(AiNames.MessageKinds.Assistant, "Voici **le total** [lien](https://example.test)");

        Assert.Multiple(
            () => Assert.Single(view.FindAll(".aih-message-markdown strong")),
            () => Assert.Empty(view.FindAll("a")),
            () => Assert.Contains("https://example.test", view.Find(".aih-message-markdown").TextContent));
    }

    [Fact]
    public void AiSourceList_ShouldLinkOnlyWebAddresses()
    {
        var view = _fixture.RenderComponent<AiSourceList>(parameters => parameters
            .Add(p => p.Sources, [new AiWebSource("<b>Boutique</b>", "https://shop.example/gilet"), new AiWebSource("Piège", "javascript:alert(1)")]));

        var link = Assert.Single(view.FindAll("a"));
        Assert.Multiple(
            () => Assert.Equal("https://shop.example/gilet", link.GetAttribute("href")),
            () => Assert.Equal("<b>Boutique</b>", link.TextContent),
            () => Assert.DoesNotContain("Piège", view.Markup));
    }

    [Fact]
    public void AiMessageView_WhenModelSendsRawHtml_ShouldNotRenderIt()
    {
        var view = Render(AiNames.MessageKinds.Assistant, "<script>alert(1)</script>");

        Assert.Empty(view.FindAll("script"));
    }

    [Fact]
    public void AiMessageView_WhenProposal_ShouldRaiseTheDraftRequestFromTheButton()
    {
        var clicks = 0;
        var view = _fixture.RenderComponent<AiMessageView>(parameters => parameters
            .Add(p => p.Message, new AiMessageResponse(Guid.NewGuid(), _conversation, AiNames.MessageKinds.Proposal, "Proposition", null, null, DateTimeOffset.UtcNow))
            .Add(p => p.TenantId, _tenant)
            .Add(p => p.OnCreateDraft, () => clicks++));

        view.Find("[data-testid='aih-proposal-draft']").Click();

        Assert.Multiple(
            () => Assert.Equal(1, clicks),
            () => Assert.Equal("chat.proposal.draft", view.Find("[data-testid='aih-proposal-draft']").TextContent));
    }

    [Fact]
    public void AiMessageView_WhenToolCall_ShouldFoldTheRawEnvelopeBehindItsCapability()
    {
        var view = Render(AiNames.MessageKinds.ToolCall, "{\"capability\":\"get_company\"}");

        Assert.Multiple(
            () => Assert.Equal("DETAILS", view.Find("details").TagName),
            () => Assert.Contains("get_company", view.Find("summary").TextContent),
            () => Assert.Contains("{\"capability\"", view.Find("pre").TextContent));
    }

    [Fact]
    public void AiMessageView_WhenNoticeKind_ShouldAnnounceItAsStatus()
    {
        var view = Render("unknown_kind", "Information");

        Assert.Equal("status", view.Find("[role]").GetAttribute("role"));
    }

    [Fact]
    public void AiMessageView_WhenConfirmationKind_ShouldRenderTheConfirmationCard()
    {
        var view = Render(AiNames.MessageKinds.Confirmation, string.Empty, action: Guid.NewGuid());

        Assert.NotEmpty(view.FindAll(".aih-message--confirmation"));
    }
}
