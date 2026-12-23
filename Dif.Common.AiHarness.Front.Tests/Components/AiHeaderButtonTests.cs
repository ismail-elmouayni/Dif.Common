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
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus());
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.OK, new PendingAiActionsResponse(0, []));

        var header = _fixture.RenderComponent<AiHeaderButton>();

        header.WaitForAssertion(() => Assert.NotEmpty(header.FindAll("#aih-header-button")));
        var button = header.Find("#aih-header-button");
        Assert.Multiple(
            () => Assert.Contains("Anthropic", button.GetAttribute("aria-label")),
            () => Assert.Contains("claude-small", button.GetAttribute("aria-label")),
            () => Assert.Contains("provider.state.connected", button.GetAttribute("title")),
            () => Assert.Equal("ok", button.GetAttribute("data-state")),
            () => Assert.Equal("false", button.GetAttribute("aria-expanded")),
            () => Assert.Equal("aih-chat-panel", button.GetAttribute("aria-controls")));
    }

    [Theory]
    [InlineData(false, false, "disabled", "policy.state.disabled")]
    [InlineData(true, true, "suspended", "policy.state.suspended")]
    [InlineData(false, true, "suspended", "policy.state.suspended")]
    public void AiHeaderButton_WhenUnavailableByPolicy_ShouldKeepTheBadgeAndExplainWhyOnHover(
        bool enabled, bool suspended, string state, string reason)
    {
        _fixture.WithAssistantHeader(enabled, suspended);

        var header = _fixture.RenderComponent<AiHeaderButton>();

        header.WaitForAssertion(() =>
        {
            var button = header.Find("#aih-header-button");
            Assert.Multiple(
                () => Assert.Equal(state, button.GetAttribute("data-state")),
                () => Assert.Contains(reason, button.GetAttribute("title")),
                () => Assert.Equal(button.GetAttribute("title"), button.GetAttribute("aria-label")));
        });
    }

    [Fact]
    public void AiHeaderButton_WhenPolicyCannotBeRead_ShouldNotClaimToBeConnected()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.OK, new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.ServiceUnavailable);

        var header = _fixture.RenderComponent<AiHeaderButton>();

        header.WaitForAssertion(() =>
        {
            var button = header.Find("#aih-header-button");
            Assert.Multiple(
                () => Assert.Equal("error", button.GetAttribute("data-state")),
                () => Assert.Contains("chat.error.unavailable", button.GetAttribute("title")));
        });
    }

    [Fact]
    public void AiHeaderButton_WhenPolicyIsSuspendedAndResumed_ShouldUpdateWithoutReloadingThePage()
    {
        _fixture.WithAssistantHeader();
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus(suspended: true));
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus());
        var header = _fixture.RenderComponent<AiHeaderButton>();
        header.WaitForAssertion(() => Assert.Equal("ok", header.Find("#aih-header-button").GetAttribute("data-state")));

        _fixture.Session.NotifyConfigurationChanged();

        header.WaitForAssertion(() => Assert.Equal("suspended", header.Find("#aih-header-button").GetAttribute("data-state")));

        _fixture.Session.NotifyConfigurationChanged();

        header.WaitForAssertion(() => Assert.Equal("ok", header.Find("#aih-header-button").GetAttribute("data-state")));
    }

    [Fact]
    public void AiHeaderButton_WhenSuspendedFromAdministration_ShouldUpdateTheBadgeImmediately()
    {
        _fixture.WithAssistantHeader().WithPolicyPage(AiTestData.Policy(true, null, ["Anthropic"]));
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus(suspended: true));
        _fixture.Http.Answer("POST", AiTestData.TenantPath("/policy/suspend"), HttpStatusCode.OK,
            AiTestData.Policy(true, AiTestData.Now, ["Anthropic"]));
        var header = _fixture.RenderComponent<AiHeaderButton>();
        var policy = _fixture.RenderPolicyPage();
        header.WaitForAssertion(() => Assert.Equal("ok", header.Find("#aih-header-button").GetAttribute("data-state")));

        policy.Find("[data-testid='aih-suspend']").Click();

        header.WaitForAssertion(() =>
        {
            var button = header.Find("#aih-header-button");
            Assert.Multiple(
                () => Assert.Equal("suspended", button.GetAttribute("data-state")),
                () => Assert.Contains("policy.state.suspended", button.GetAttribute("title")));
        });
    }

    [Fact]
    public async Task AiHeaderButton_WhenAnOlderRefreshFinishesLast_ShouldKeepTheLatestState()
    {
        var gate = new TaskCompletionSource();
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.AnswerAfter("GET", "/ai/connections", HttpStatusCode.OK, gate.Task,
            new[] { AiTestData.Connection(active: true) });
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/status"), HttpStatusCode.OK, AiTestData.TenantStatus());
        _fixture.WithAssistantHeader(suspended: true);
        var header = _fixture.RenderComponent<AiHeaderButton>();

        await header.InvokeAsync(_fixture.Session.NotifyConfigurationChanged);
        header.WaitForAssertion(() => Assert.Equal("suspended", header.Find("#aih-header-button").GetAttribute("data-state")));
        gate.SetResult();
        await header.InvokeAsync(() => Task.CompletedTask);

        Assert.Multiple(
            () => Assert.Equal("suspended", header.Find("#aih-header-button").GetAttribute("data-state")),
            () => Assert.Contains("policy.state.suspended", header.Find("#aih-header-button").GetAttribute("title")));
    }

    [Fact]
    public void AiHeaderButton_WhenRefreshingConnectionsFails_ShouldKeepTheProviderAndExplainTheError()
    {
        _fixture.WithAssistantHeader();
        _fixture.Http.Answer("GET", "/ai/connections", HttpStatusCode.ServiceUnavailable);
        var header = _fixture.RenderComponent<AiHeaderButton>();
        header.WaitForAssertion(() => Assert.Equal("ok", header.Find("#aih-header-button").GetAttribute("data-state")));

        _fixture.Session.NotifyConfigurationChanged();

        header.WaitForAssertion(() =>
        {
            var button = header.Find("#aih-header-button");
            Assert.Multiple(
                () => Assert.Equal("error", button.GetAttribute("data-state")),
                () => Assert.Contains("Anthropic", button.GetAttribute("title")),
                () => Assert.Contains("chat.error.unavailable", button.GetAttribute("title")));
        });
    }

    [Fact]
    public async Task AiHeaderButton_WhenPendingRefreshFails_ShouldKeepTheKnownConfirmationCount()
    {
        _fixture.WithAssistantHeader(pendingCount: 3);
        _fixture.Http.Answer("GET", AiTestData.TenantPath("/actions/pending"), HttpStatusCode.ServiceUnavailable);
        var header = _fixture.RenderComponent<AiHeaderButton>();
        header.WaitForAssertion(() => Assert.Equal("3", header.Find("[data-testid='aih-pending-count']").TextContent));

        await header.InvokeAsync(_fixture.Session.NotifyPendingChanged);

        Assert.Equal("3", header.Find("[data-testid='aih-pending-count']").TextContent);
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
