using System.Net;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Chat;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class AiHeaderButtonTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void AiHeaderButton_WhenNoUsableProvider_ShouldStayHidden()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, Array.Empty<Dif.Common.AiHarness.Contracts.AiConnectionResponse>());
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus());

        var header = _fixture.RenderComponent<AiHeaderButton>();

        Assert.Empty(header.FindAll("#aih-header-button"));
    }

    [Fact]
    public void AiHeaderButton_WhenActiveConnection_ShouldNameProviderModelAndStateAndControlThePanel()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(0, []));

        var header = _fixture.RenderComponent<AiHeaderButton>();

        header.WaitForAssertion(() => Assert.NotEmpty(header.FindAll("#aih-header-button")));
        var button = header.Find("#aih-header-button");
        Assert.Multiple(
            () => Assert.Contains("Anthropic", button.GetAttribute("aria-label")),
            () => Assert.Contains("claude-small", button.GetAttribute("aria-label")),
            () => Assert.Equal("false", button.GetAttribute("aria-expanded")),
            () => Assert.Equal("aih-chat-panel", button.GetAttribute("aria-controls")));
    }

    [Fact]
    public void AiHeaderButton_WhenAConfirmationIsDecided_ShouldReadThePendingCountAgain_AC7_1()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(2, []));
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(0, []));
        var header = _fixture.RenderComponent<AiHeaderButton>();
        header.WaitForAssertion(() => Assert.Equal(2, _fixture.Session.PendingCount));

        _fixture.Session.NotifyPendingChanged();

        header.WaitForAssertion(() => Assert.Equal(0, _fixture.Session.PendingCount));
    }

    [Fact]
    public void AiHeaderButton_WhenClicked_ShouldToggleTheSharedSession()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(0, []));
        var header = _fixture.RenderComponent<AiHeaderButton>();
        header.WaitForAssertion(() => Assert.NotEmpty(header.FindAll("#aih-header-button")));

        header.Find("#aih-header-button").Click();

        Assert.Multiple(
            () => Assert.True(_fixture.Session.IsOpen),
            () => Assert.Equal("true", header.Find("#aih-header-button").GetAttribute("aria-expanded")));
    }

    [Fact]
    public void AiHeaderButton_WhenConfirmationsWait_ShouldShowTheirCount()
    {
        _fixture.WithTenant(AiTestData.Tenant).WithPendingCount(3);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(3, []));

        var header = _fixture.RenderComponent<AiHeaderButton>();

        header.WaitForAssertion(() => Assert.Equal("3", header.Find("[data-testid='aih-pending-count']").TextContent));
    }
}
