using System.Net;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Chat;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiChatPanelTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiChatPanel_WhenSessionIsClosed_ShouldBeHidden()
    {
        var panel = _fixture.RenderComponent<AiChatPanel>();

        var aside = panel.Find("aside#aih-chat-panel");
        Assert.NotNull(aside.GetAttribute("hidden"));
    }

    [Fact]
    public void AiChatPanel_WhenOpened_ShouldExposeTheLogAndTheComposerWithTheirKeys()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/conversations"), HttpStatusCode.OK, AiTestData.Paged<AiConversationResponse>(0));
        var panel = _fixture.OpenPanel().RenderComponent<AiChatPanel>();

        panel.WaitForAssertion(() => Assert.NotEmpty(panel.FindAll("[role='log']")));

        Assert.Multiple(
            () => Assert.Null(panel.Find("aside#aih-chat-panel").GetAttribute("hidden")),
            () => Assert.Equal("chat.log", panel.Find("[role='log']").GetAttribute("aria-label")),
            () => Assert.Equal("chat.empty", panel.Find(".aih-chat-empty").TextContent),
            () => Assert.Equal("chat.composer.label", panel.Find("label[for='aih-message']").TextContent));
    }

    [Fact]
    public void AiChatPanel_WhenEscapeIsPressed_ShouldCloseTheSession()
    {
        _fixture.OpenPanel();
        var panel = _fixture.RenderComponent<AiChatPanel>();

        panel.Find("aside#aih-chat-panel").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

        Assert.False(_fixture.Session.IsOpen);
    }

    [Fact]
    public void AiChatPanel_WhenNoTenant_ShouldExplainThatATenantIsNeeded()
    {
        _fixture.OpenPanel();
        var panel = _fixture.RenderComponent<AiChatPanel>();

        panel.WaitForAssertion(() => Assert.Equal("chat.notice.noTenant", panel.Find("[data-severity='info']").TextContent.Trim()));
    }

    [Fact]
    public void AiChatPanel_WhenNothingIsTyped_ShouldKeepTheSendButtonDisabled()
    {
        _fixture.WithTenant(AiTestData.Tenant).OpenPanel();
        var panel = _fixture.RenderComponent<AiChatPanel>();

        panel.WaitForAssertion(() => Assert.NotNull(panel.Find("[data-testid='aih-send']").GetAttribute("disabled")));
    }

    [Fact]
    public void AiChatPanel_WhenHostTextIsReplaced_ShouldShowTheHostText()
    {
        _fixture.WithText("chat.title", "Mon assistant").OpenPanel();
        var panel = _fixture.RenderComponent<AiChatPanel>();

        Assert.Equal("Mon assistant", panel.Find("h2").TextContent);
    }
}
