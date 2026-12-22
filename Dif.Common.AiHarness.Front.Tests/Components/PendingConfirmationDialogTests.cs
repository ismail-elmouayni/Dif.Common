using System.Net;
using Bunit;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;
using Dif.Common.AiHarness.Web.Components.Shared.Chat;

namespace Dif.Common.AiHarness.Front.Tests.Components;

public sealed class PendingConfirmationDialogTests : IDisposable
{
    private readonly AiWebFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void PendingConfirmationDialog_WhenSeveralActionsWait_ShouldListEachWithItsOpenButton_AC7_1()
    {
        var first = new PendingAiActionDto(AiTestData.ActionId, "rename_item", null, AiTestData.Now, null, [], []);
        var second = new PendingAiActionDto(AiTestData.OtherConversationId, "write_item", null, AiTestData.Now, null, [], []);

        var dialog = _fixture.RenderComponent<PendingConfirmationDialog>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.Actions, [first, second])
            .Add(p => p.ReturnFocusId, "aih-pending-open"));

        Assert.Multiple(
            () => Assert.Equal(2, dialog.FindAll("li[data-action-id]").Count),
            () => Assert.Equal(AiTestData.ActionId.ToString(), dialog.Find("li[data-action-id]").GetAttribute("data-action-id")),
            () => Assert.Equal(2, dialog.FindAll(".aih-pending-item button").Count));
    }

    [Fact]
    public void PendingConfirmationDialog_WhenASingleActionWaits_ShouldOpenItAtOnce_AC7_1()
    {
        var only = new PendingAiActionDto(AiTestData.ActionId, "rename_item", null, AiTestData.Now, null, [], []);

        var dialog = _fixture.RenderComponent<PendingConfirmationDialog>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.Actions, [only])
            .Add(p => p.ReturnFocusId, "aih-pending-open"));

        Assert.Multiple(
            () => Assert.Empty(dialog.FindAll("li[data-action-id]")),
            () => Assert.Contains(AiTestData.ActionId.ToString(), dialog.Find("a").GetAttribute("href"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PendingConfirmationDialog_WhenNoActionWaits_ShouldSayNothingIsPending_AC7_1()
    {
        var dialog = _fixture.RenderComponent<PendingConfirmationDialog>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.Actions, [])
            .Add(p => p.ReturnFocusId, "aih-pending-open"));

        Assert.Multiple(
            () => Assert.Empty(dialog.FindAll("li[data-action-id]")),
            () => Assert.Single(dialog.FindAll("[role='status']")));
    }

    [Fact]
    public void PendingConfirmationDialog_WhenDecided_ShouldNotifyTheSharedSessionOfThePendingChange_AC7_1()
    {
        _fixture.WithTenant(AiTestData.Tenant);
        _fixture.Http.Answer("GET", AiTestData.TenantPath($"/actions/{AiTestData.ActionId:D}"), HttpStatusCode.OK, AiTestData.Action());
        _fixture.Http.Answer("POST", AiTestData.TenantPath($"/actions/{AiTestData.ActionId:D}/decision"), HttpStatusCode.OK, AiTestData.Action(status: "Succeeded"));
        var only = new PendingAiActionDto(AiTestData.ActionId, "rename_item", null, AiTestData.Now, null, [], []);
        var notified = 0;
        _fixture.Session.PendingChanged += () => notified++;
        var dialog = _fixture.RenderComponent<PendingConfirmationDialog>(parameters => parameters
            .Add(p => p.TenantId, AiTestData.Tenant)
            .Add(p => p.Actions, [only])
            .Add(p => p.ReturnFocusId, "aih-pending-open"));
        dialog.WaitForAssertion(() => Assert.NotEmpty(dialog.FindAll("[data-testid='aih-confirm-approve']")));

        dialog.Find("[data-testid='aih-confirm-approve']").Click();

        dialog.WaitForAssertion(() => Assert.Equal(1, notified));
    }
}
