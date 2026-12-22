using Bunit;
using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Web.Components.Ui;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiNoticeViewTests : IDisposable
{
    private static readonly Guid _tenant = new("6f0c3e52-2a7d-4f5b-9c1e-3b8a7d2e1f40");

    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Theory]
    [InlineData(AiNoticeSeverity.Info, "status")]
    [InlineData(AiNoticeSeverity.Warning, "alert")]
    [InlineData(AiNoticeSeverity.Error, "alert")]
    public void AiNoticeView_ShouldUseTheRoleOfItsSeverity(AiNoticeSeverity severity, string role)
    {
        var notice = _fixture.RenderComponent<AiNoticeView>(parameters => parameters
            .Add(p => p.Notice, new AiNotice("Message", severity)));

        Assert.Equal(role, notice.Find(".aih-alert").GetAttribute("role"));
    }

    [Fact]
    public void AiNoticeView_WhenAdministratorNoticeAndTenant_ShouldLinkToThePolicyPage()
    {
        var notice = _fixture.RenderComponent<AiNoticeView>(parameters => parameters
            .Add(p => p.Notice, new AiNotice("Suspendu", AiNoticeSeverity.Warning, LinksToPolicy: true))
            .Add(p => p.TenantId, _tenant));

        Assert.Equal($"/companies/{_tenant:D}/ai-policy", notice.Find("a").GetAttribute("href"));
    }

    [Fact]
    public void AiNoticeView_WhenNoTenant_ShouldNotShowThePolicyLink()
    {
        var notice = _fixture.RenderComponent<AiNoticeView>(parameters => parameters
            .Add(p => p.Notice, new AiNotice("Suspendu", AiNoticeSeverity.Warning, LinksToPolicy: true)));

        Assert.Empty(notice.FindAll("a"));
    }

    [Fact]
    public void AiNoticeView_WhenConnectionsLinkIsFlagged_ShouldLinkToTheAccountPageWithTheHostText()
    {
        var notice = _fixture.RenderComponent<AiNoticeView>(parameters => parameters
            .Add(p => p.Notice, new AiNotice("Pas de connexion", AiNoticeSeverity.Info, LinksToConnections: true)));

        Assert.Multiple(
            () => Assert.Equal("/account/ai", notice.Find("a").GetAttribute("href")),
            () => Assert.Equal("chat.notice.configure", notice.Find("a").TextContent));
    }
}
